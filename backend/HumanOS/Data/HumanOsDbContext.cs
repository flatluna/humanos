using HumanOS.Models.Agents;
using HumanOS.Models.Assessments;
using HumanOS.Models.Capabilities;
using HumanOS.Models.Capabilities.Graph;
using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using HumanOS.EnterpriseEvolution.Culture.Models;
using HumanOS.EnterpriseEvolution.Transformation.Models;
using HumanOS.Models.Evidence;
using HumanOS.Models.Gamification;
using HumanOS.Models.Goals;
using HumanOS.Models.GrowthActions;
using HumanOS.Models.JobDescriptions;
using HumanOS.Models.Learning;
using HumanOS.Models.Localization;
using HumanOS.Models.Motivations;
using HumanOS.Models.OrgStructure;
using HumanOS.Models.People;
using HumanOS.Models.Practice;
using HumanOS.Models.Programs;
using HumanOS.Models.Projects;
using HumanOS.Models.Recall;
using HumanOS.Models.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.Data;

public sealed class HumanOsDbContext : DbContext
{
    public HumanOsDbContext(
        DbContextOptions<HumanOsDbContext> options)
        : base(options)
    {
    }

    public DbSet<Tenant> Tenants => Set<Tenant>();

    public DbSet<Models.Family.FamilyMaster> FamilyMasters =>
        Set<Models.Family.FamilyMaster>();

    public DbSet<Models.Family.FamilyMember> FamilyMembers =>
        Set<Models.Family.FamilyMember>();

    public DbSet<Models.Family.FamilyMemberEducation> FamilyMemberEducations =>
        Set<Models.Family.FamilyMemberEducation>();

    /// <summary>Per-tenant quota/limit overrides (Azure-style service
    /// limits, 2026-10-04) — see <see cref="HumanOS.Models.Tenancy.TenantServiceQuota"/>
    /// and <see cref="HumanOS.Services.QuotaCatalog"/>.</summary>
    public DbSet<HumanOS.Models.Tenancy.TenantServiceQuota> TenantServiceQuotas => Set<HumanOS.Models.Tenancy.TenantServiceQuota>();

    public DbSet<Person> People => Set<Person>();

    public DbSet<PersonProfile> PersonProfiles => Set<PersonProfile>();

    public DbSet<TenantInvitation> TenantInvitations => Set<TenantInvitation>();

    /// <summary>Per-Person résumé/CV (address, LinkedIn, objective,
    /// skills, work experience, education, etc.), extracted by
    /// <see cref="HumanOS.Agents.ResumeExtractionAgent"/> from pasted raw
    /// text — see <see cref="PersonResume"/>.</summary>
    public DbSet<PersonResume> PersonResumes => Set<PersonResume>();

    /// <summary>Per-Person CQI Workspace profile (HermanScience CQI
    /// assessment report insights), extracted by
    /// <see cref="HumanOS.Agents.CqiReportExtractionAgent"/> from an
    /// uploaded PDF — see <see cref="PersonCqiProfile"/>.</summary>
    public DbSet<PersonCqiProfile> PersonCqiProfiles => Set<PersonCqiProfile>();

    /// <summary>Latest academic interests and learning preferences captured
    /// for each person.</summary>
    public DbSet<PersonAcademicPreferences> PersonAcademicPreferences => Set<PersonAcademicPreferences>();

    /// <summary>The latest AI-generated career development plan (skill
    /// gap vs. JobRole + recommended catalog Programs) for a Person — see
    /// <see cref="PersonCareerPlan"/> and
    /// <see cref="HumanOS.Agents.CareerDevelopmentPlanAgent"/>.</summary>
    public DbSet<PersonCareerPlan> PersonCareerPlans => Set<PersonCareerPlan>();

    /// <summary>Saved "Grow With Us" searches (2026-09-28) — history of
    /// generated growth plans, one row per generation.</summary>
    public DbSet<GrowWithUsSavedSearch> GrowWithUsSavedSearches => Set<GrowWithUsSavedSearch>();

    public DbSet<ContentRecommendationSavedSearch> ContentRecommendationSavedSearches => Set<ContentRecommendationSavedSearch>();

    /// <summary>"Practica y refuerza" (2026-09-28) — AI-generated reinforcement
    /// exercises for an already-completed course, cached per (Person, Capability).</summary>
    public DbSet<HumanOS.Models.Learning.PracticeSession> PracticeSessions => Set<HumanOS.Models.Learning.PracticeSession>();

    public DbSet<HumanOS.Models.Learning.PracticeAttempt> PracticeAttempts => Set<HumanOS.Models.Learning.PracticeAttempt>();

    public DbSet<HumanProfile> HumanProfiles => Set<HumanProfile>();

    public DbSet<HumanState> HumanStates => Set<HumanState>();

    public DbSet<PersonCurrentSituation> PersonCurrentSituations =>
        Set<PersonCurrentSituation>();

    public DbSet<PersonFutureDirection> PersonFutureDirections =>
        Set<PersonFutureDirection>();

    public DbSet<PersonStartingPoint> PersonStartingPoints =>
        Set<PersonStartingPoint>();

    public DbSet<GrowthAction> GrowthActions => Set<GrowthAction>();

    public DbSet<Agent> Agents => Set<Agent>();

    public DbSet<AgentMessage> AgentMessages => Set<AgentMessage>();

    public DbSet<Language> Languages => Set<Language>();

    public DbSet<CapabilityDomain> CapabilityDomains =>
        Set<CapabilityDomain>();

    public DbSet<CapabilityDomainTranslation>
        CapabilityDomainTranslations =>
        Set<CapabilityDomainTranslation>();

    public DbSet<Subject> Subjects => Set<Subject>();

    public DbSet<SubjectTranslation> SubjectTranslations =>
        Set<SubjectTranslation>();

    public DbSet<Capability> Capabilities => Set<Capability>();

    public DbSet<CapabilityTranslation> CapabilityTranslations =>
        Set<CapabilityTranslation>();

    public DbSet<PersonCapability> PersonCapabilities =>
        Set<PersonCapability>();

    /// <summary>Explicit "Inscribirme" record for a standalone Capability
    /// (2026-07-24) — see <see cref="CapabilityEnrollment"/>.</summary>
    public DbSet<CapabilityEnrollment> CapabilityEnrollments =>
        Set<CapabilityEnrollment>();

    public DbSet<CapabilityEvidence> CapabilityEvidence =>
        Set<CapabilityEvidence>();

    public DbSet<CapabilityPractice> CapabilityPractices =>
        Set<CapabilityPractice>();

    public DbSet<RecallAttempt> RecallAttempts =>
        Set<RecallAttempt>();

    public DbSet<Goal> Goals => Set<Goal>();

    public DbSet<GoalTranslation> GoalTranslations =>
        Set<GoalTranslation>();

    public DbSet<GoalCapability> GoalCapabilities =>
        Set<GoalCapability>();

    public DbSet<PersonGoal> PersonGoals => Set<PersonGoal>();

    public DbSet<Motivation> Motivations => Set<Motivation>();

    public DbSet<MotivationTranslation> MotivationTranslations =>
        Set<MotivationTranslation>();

    public DbSet<PersonMotivation> PersonMotivations =>
        Set<PersonMotivation>();

    public DbSet<Project> Projects => Set<Project>();

    public DbSet<ProjectTranslation> ProjectTranslations =>
        Set<ProjectTranslation>();

    public DbSet<PersonProject> PersonProjects =>
        Set<PersonProject>();

    public DbSet<Evidence> Evidence => Set<Evidence>();

    public DbSet<Assessment> Assessments => Set<Assessment>();

    public DbSet<AssessmentAttempt> AssessmentAttempts =>
        Set<AssessmentAttempt>();

    public DbSet<JobDescriptionRecord> JobDescriptions =>
        Set<JobDescriptionRecord>();

    public DbSet<CapabilityLevel> CapabilityLevels =>
        Set<CapabilityLevel>();

    public DbSet<CapabilityModule> CapabilityModules =>
        Set<CapabilityModule>();

    public DbSet<CapabilityModuleMetric> CapabilityModuleMetrics =>
        Set<CapabilityModuleMetric>();

    public DbSet<CapabilityModuleVerification> CapabilityModuleVerifications =>
        Set<CapabilityModuleVerification>();

    public DbSet<CapabilityModuleSuccessCriterionResult> CapabilityModuleSuccessCriterionResults =>
        Set<CapabilityModuleSuccessCriterionResult>();

    public DbSet<CapabilityKnowledgeChunk> CapabilityKnowledgeChunks =>
        Set<CapabilityKnowledgeChunk>();

    public DbSet<CapabilityModuleChapter> CapabilityModuleChapters =>
        Set<CapabilityModuleChapter>();

    public DbSet<CapabilityGraph> CapabilityGraphs =>
        Set<CapabilityGraph>();

    public DbSet<CapabilityGraphNode> CapabilityGraphNodes =>
        Set<CapabilityGraphNode>();

    public DbSet<CapabilityGraphEdge> CapabilityGraphEdges =>
        Set<CapabilityGraphEdge>();

    /// <summary>Professor-given names for computed graph "levels"/tiers
    /// (2026-07-30) — see <see cref="CapabilityGraphLevel"/>.</summary>
    public DbSet<CapabilityGraphLevel> CapabilityGraphLevels =>
        Set<CapabilityGraphLevel>();

    public DbSet<CapabilityGraphNodeIllustration> CapabilityGraphNodeIllustrations =>
        Set<CapabilityGraphNodeIllustration>();

    /// <summary>Persisted per-agent-call token usage for the cost-per-
    /// capability dashboard (2026-07-23) — see
    /// <see cref="CapabilityGenerationUsage"/>.</summary>
    public DbSet<CapabilityGenerationUsage> CapabilityGenerationUsages =>
        Set<CapabilityGenerationUsage>();

    /// <summary>Per-call Buddy Realtime voice session durations (2026-10-01) —
    /// see <see cref="Models.People.BuddySessionUsage"/>.</summary>
    public DbSet<Models.People.BuddySessionUsage> BuddySessionUsages =>
        Set<Models.People.BuddySessionUsage>();

    /// <summary>Per-turn Buddy TEXT chat real token usage (2026-10-04) — see
    /// <see cref="Models.People.BuddyChatUsage"/>.</summary>
    public DbSet<Models.People.BuddyChatUsage> BuddyChatUsages =>
        Set<Models.People.BuddyChatUsage>();

    /// <summary>On-demand "Profundizar" knowledge expansion cache, one row
    /// per node (2026-07-20) — see
    /// <see cref="CapabilityGraphNodeKnowledgeExpansion"/>.</summary>
    public DbSet<CapabilityGraphNodeKnowledgeExpansion> CapabilityGraphNodeKnowledgeExpansions =>
        Set<CapabilityGraphNodeKnowledgeExpansion>();

    /// <summary>Per-node embedded knowledge chunks used for cross-node RAG
    /// (2026-07-20) — see <see cref="CapabilityGraphNodeKnowledgeChunk"/>.</summary>
    public DbSet<CapabilityGraphNodeKnowledgeChunk> CapabilityGraphNodeKnowledgeChunks =>
        Set<CapabilityGraphNodeKnowledgeChunk>();

    public DbSet<NodeExperienceBlueprint> NodeExperienceBlueprints =>
        Set<NodeExperienceBlueprint>();

    public DbSet<NodeExperienceBlueprintStep> NodeExperienceBlueprintSteps =>
        Set<NodeExperienceBlueprintStep>();

    public DbSet<BlueprintValidation> BlueprintValidations =>
        Set<BlueprintValidation>();

    public DbSet<BlueprintValidationIssue> BlueprintValidationIssues =>
        Set<BlueprintValidationIssue>();

    public DbSet<BlueprintValidationMetric> BlueprintValidationMetrics =>
        Set<BlueprintValidationMetric>();

    public DbSet<LearningSession> LearningSessions =>
        Set<LearningSession>();

    public DbSet<LearningSessionNode> LearningSessionNodes =>
        Set<LearningSessionNode>();

    public DbSet<LearningSessionStep> LearningSessionSteps =>
        Set<LearningSessionStep>();

    /// <summary>Explicit "Inscribirme" record for a Program, created
    /// directly from the catalog (2026-07-25) — see
    /// <see cref="Models.Programs.ProgramEnrollment"/>.</summary>
    public DbSet<Models.Programs.ProgramEnrollment> ProgramEnrollments =>
        Set<Models.Programs.ProgramEnrollment>();

    public DbSet<LearningEvidence> LearningEvidences =>
        Set<LearningEvidence>();

    public DbSet<LearningAssessmentResult> LearningAssessmentResults =>
        Set<LearningAssessmentResult>();

    /// <summary>Completed "Reactivar Engrama" full voice-review sessions —
    /// see <see cref="EngramReviewCompletion"/>.</summary>
    public DbSet<EngramReviewCompletion> EngramReviewCompletions =>
        Set<EngramReviewCompletion>();

    /// <summary>Every "Reactivar Engrama" voice session's real duration,
    /// regardless of whether it finished (2026-10-04) — see
    /// <see cref="EngramReviewSessionUsage"/>.</summary>
    public DbSet<EngramReviewSessionUsage> EngramReviewSessionUsages =>
        Set<EngramReviewSessionUsage>();

    /// <summary>Impact score for an Engram evaluated for an Employee within a Course/Document —
    /// see <see cref="EngramImpactScore"/>.</summary>
    public DbSet<EngramImpactScore> EngramImpactScores =>
        Set<EngramImpactScore>();

    /// <summary>Dynamic-assessment attempt cycles (5 questions, one at a
    /// time, never a fixed bank) for a node's Assessment step — see
    /// <see cref="Models.Learning.AssessmentRound"/>.</summary>
    public DbSet<AssessmentRound> AssessmentRounds =>
        Set<AssessmentRound>();

    /// <summary>Individual dynamically-generated questions within an
    /// <see cref="Models.Learning.AssessmentRound"/>.</summary>
    public DbSet<AssessmentQuestion> AssessmentQuestions =>
        Set<AssessmentQuestion>();

    /// <summary>Technical infrastructure table for the Interactive Learning
    /// Runtime's Workflow checkpointing — NOT a domain entity, see
    /// <see cref="RuntimeWorkflowCheckpoint"/>'s doc comment.</summary>
    public DbSet<RuntimeWorkflowCheckpoint> RuntimeWorkflowCheckpoints =>
        Set<RuntimeWorkflowCheckpoint>();

    /// <summary>Technical infrastructure table (fixed Paso 9, 2026-07-15) —
    /// see <see cref="RuntimeSessionStatus"/>'s doc comment for the real
    /// resume-hang bug this closes.</summary>
    public DbSet<RuntimeSessionStatus> RuntimeSessionStatuses =>
        Set<RuntimeSessionStatus>();

    /// <summary>Curated learning paths grouping an ordered sequence of
    /// existing Capabilities (2026-07-23) — see <see cref="LearningProgram"/>.</summary>
    public DbSet<LearningProgram> Programs =>
        Set<LearningProgram>();

    public DbSet<ProgramTranslation> ProgramTranslations =>
        Set<ProgramTranslation>();

    public DbSet<ProgramCapability> ProgramCapabilities =>
        Set<ProgramCapability>();

    /// <summary>Tenant org-chart tree (Área/Departamento/Equipo, all the
    /// same self-referencing node) — see <see cref="Department"/>.</summary>
    public DbSet<Department> Departments => Set<Department>();

    /// <summary>Org-authored "puesto" templates attached to a Department —
    /// see <see cref="JobRole"/>.</summary>
    public DbSet<JobRole> JobRoles => Set<JobRole>();

    /// <summary>Department↔JobRole many-to-many junction — see
    /// <see cref="DepartmentJobRole"/>.</summary>
    public DbSet<DepartmentJobRole> DepartmentJobRoles => Set<DepartmentJobRole>();

    /// <summary>Reusable, catalog-level training requirements shareable
    /// across many JobRoles — see <see cref="Skill"/>.</summary>
    public DbSet<Skill> Skills => Set<Skill>();

    /// <summary>JobRole↔Skill many-to-many join — see
    /// <see cref="JobRoleSkill"/>.</summary>
    public DbSet<JobRoleSkill> JobRoleSkills => Set<JobRoleSkill>();

    /// <summary>Reusable, catalog-level activities shareable
    /// across many JobRoles — see <see cref="Activity"/>.</summary>
    public DbSet<Activity> Activities => Set<Activity>();

    /// <summary>JobRole↔Activity many-to-many join — see
    /// <see cref="JobRoleActivity"/>.</summary>
    public DbSet<JobRoleActivity> JobRoleActivities => Set<JobRoleActivity>();

    /// <summary>Reusable, catalog-level key responsibilities shareable
    /// across many JobRoles — see <see cref="Responsibility"/>.</summary>
    public DbSet<Responsibility> Responsibilities => Set<Responsibility>();

    /// <summary>JobRole↔Responsibility many-to-many join — see
    /// <see cref="JobRoleResponsibility"/>.</summary>
    public DbSet<JobRoleResponsibility> JobRoleResponsibilities => Set<JobRoleResponsibility>();

    /// <summary>Reusable, catalog-level experience requirements shareable
    /// across many JobRoles — see <see cref="ExperienceRequirement"/>.</summary>
    public DbSet<ExperienceRequirement> ExperienceRequirements => Set<ExperienceRequirement>();

    /// <summary>JobRole↔ExperienceRequirement many-to-many join — see
    /// <see cref="JobRoleExperienceRequirement"/>.</summary>
    public DbSet<JobRoleExperienceRequirement> JobRoleExperienceRequirements => Set<JobRoleExperienceRequirement>();

    /// <summary>Reusable, catalog-level certifications shareable
    /// across many JobRoles — see <see cref="Certification"/>.</summary>
    public DbSet<Certification> Certifications => Set<Certification>();

    /// <summary>JobRole↔Certification many-to-many join — see
    /// <see cref="JobRoleCertification"/>.</summary>
    public DbSet<JobRoleCertification> JobRoleCertifications => Set<JobRoleCertification>();

    /// <summary>Reusable, catalog-level tools or technologies shareable
    /// across many JobRoles — see <see cref="Tool"/>.</summary>
    public DbSet<Tool> Tools => Set<Tool>();

    /// <summary>JobRole↔Tool many-to-many join — see
    /// <see cref="JobRoleTool"/>.</summary>
    public DbSet<JobRoleTool> JobRoleTools => Set<JobRoleTool>();

    /// <summary>Traditional (Coursera-style) course chapters — see
    /// <see cref="Models.Capabilities.Traditional.CapabilityChapter"/>.</summary>
    public DbSet<Models.Capabilities.Traditional.CapabilityChapter> CapabilityChapters =>
        Set<Models.Capabilities.Traditional.CapabilityChapter>();

    public DbSet<Models.Capabilities.Traditional.CapabilityLesson> CapabilityLessons =>
        Set<Models.Capabilities.Traditional.CapabilityLesson>();

    public DbSet<Models.Capabilities.Traditional.CapabilityLessonCard> CapabilityLessonCards =>
        Set<Models.Capabilities.Traditional.CapabilityLessonCard>();

    public DbSet<Models.Capabilities.Traditional.CapabilityChapterExamQuestion> CapabilityChapterExamQuestions =>
        Set<Models.Capabilities.Traditional.CapabilityChapterExamQuestion>();

    public DbSet<Models.Capabilities.Traditional.CapabilityTraditionalIllustration> CapabilityTraditionalIllustrations =>
        Set<Models.Capabilities.Traditional.CapabilityTraditionalIllustration>();

    /// <summary>Step 1 of the new TOC-driven Studio pipeline — see
    /// <see cref="Models.Capabilities.Studio.StructuredLearningDocument"/>.</summary>
    public DbSet<Models.Capabilities.Studio.StructuredLearningDocument> StructuredLearningDocuments =>
        Set<Models.Capabilities.Studio.StructuredLearningDocument>();

    public DbSet<Models.Capabilities.Studio.StructuredLearningDocumentVisibilityAudit> StructuredLearningDocumentVisibilityAudits =>
        Set<Models.Capabilities.Studio.StructuredLearningDocumentVisibilityAudit>();

    public DbSet<Models.Capabilities.Studio.StructuredLearningDocumentProgramMembership> StructuredLearningDocumentProgramMemberships =>
        Set<Models.Capabilities.Studio.StructuredLearningDocumentProgramMembership>();

    public DbSet<Models.Capabilities.Studio.StructuredLearningDocumentSection> StructuredLearningDocumentSections =>
        Set<Models.Capabilities.Studio.StructuredLearningDocumentSection>();

    /// <summary>Per-chapter/module logo + image-style overrides (2026-11-12) —
    /// see <see cref="Models.Capabilities.Studio.StructuredLearningChapterDesign"/>.</summary>
    public DbSet<Models.Capabilities.Studio.StructuredLearningChapterDesign> StructuredLearningChapterDesigns =>
        Set<Models.Capabilities.Studio.StructuredLearningChapterDesign>();

    /// <summary>Source-text edit history (2026-11-11) — see
    /// <see cref="Models.Capabilities.Studio.StructuredLearningSectionTextVersion"/>.</summary>
    public DbSet<Models.Capabilities.Studio.StructuredLearningSectionTextVersion> StructuredLearningSectionTextVersions =>
        Set<Models.Capabilities.Studio.StructuredLearningSectionTextVersion>();

    public DbSet<Models.Capabilities.Studio.StructuredLearningKnowledgeFact> StructuredLearningKnowledgeFacts =>
        Set<Models.Capabilities.Studio.StructuredLearningKnowledgeFact>();

    public DbSet<Models.Capabilities.Studio.StructuredLearningKnowledgeFactGraphPathStep> StructuredLearningKnowledgeFactGraphPathSteps =>
        Set<Models.Capabilities.Studio.StructuredLearningKnowledgeFactGraphPathStep>();

    /// <summary>Explicit "Inscribirme" record for a Structured Learning
    /// document — see <see cref="Models.Capabilities.Studio.StructuredLearningDocumentEnrollment"/>.</summary>
    public DbSet<Models.Capabilities.Studio.StructuredLearningDocumentEnrollment> StructuredLearningDocumentEnrollments =>
        Set<Models.Capabilities.Studio.StructuredLearningDocumentEnrollment>();

    /// <summary>Knowledge Graph (2026-08-14) — tenant-wide canonical
    /// entity catalog, populated by
    /// <see cref="HumanOS.Services.StructuredLearningEntityExtractionService"/>
    /// right after Step 2 (extraction).</summary>
    public DbSet<Models.Capabilities.Studio.StructuredLearningEntity> StructuredLearningEntities =>
        Set<Models.Capabilities.Studio.StructuredLearningEntity>();

    /// <summary>Knowledge Graph (2026-08-14) — many-to-many entity-to-
    /// engram links with preserved source evidence, see
    /// <see cref="Models.Capabilities.Studio.StructuredLearningEntitySection"/>.</summary>
    public DbSet<Models.Capabilities.Studio.StructuredLearningEntitySection> StructuredLearningEntitySections =>
        Set<Models.Capabilities.Studio.StructuredLearningEntitySection>();

    public DbSet<Models.Capabilities.Studio.StructuredLearningConnection> StructuredLearningConnections =>
        Set<Models.Capabilities.Studio.StructuredLearningConnection>();

    /// <summary>Knowledge Graph \u2014 Master de Clases de Entidad (2026-08-14,
    /// Fase 1), scoped by (TenantId, SubjectId) domain. See
    /// <see cref="Models.Capabilities.Studio.StructuredLearningEntityClass"/>.</summary>
    public DbSet<Models.Capabilities.Studio.StructuredLearningEntityClass> StructuredLearningEntityClasses =>
        Set<Models.Capabilities.Studio.StructuredLearningEntityClass>();

    /// <summary>Knowledge Graph — Master de Clases de Arista (2026-08-15,
    /// Fase 3), scoped by (TenantId, SubjectId) domain. See
    /// <see cref="Models.Capabilities.Studio.StructuredLearningRelationshipClass"/>.</summary>
    public DbSet<Models.Capabilities.Studio.StructuredLearningRelationshipClass> StructuredLearningRelationshipClasses =>
        Set<Models.Capabilities.Studio.StructuredLearningRelationshipClass>();

    /// <summary>Knowledge Graph — Catálogo de Tipos/Temas (2026-08-16),
    /// scoped by (TenantId, SubjectId) domain. See
    /// <see cref="Models.Capabilities.Studio.StructuredLearningTopic"/>.</summary>
    public DbSet<Models.Capabilities.Studio.StructuredLearningTopic> StructuredLearningTopics =>
        Set<Models.Capabilities.Studio.StructuredLearningTopic>();

    /// <summary>One real student "entry" into an engram (2026-10-02) — see
    /// <see cref="Models.Capabilities.Studio.StructuredLearningEngramSession"/>.</summary>
    public DbSet<Models.Capabilities.Studio.StructuredLearningEngramSession> StructuredLearningEngramSessions =>
        Set<Models.Capabilities.Studio.StructuredLearningEngramSession>();

    /// <summary>Per-step start/completion timestamps within one engram
    /// session (2026-10-02) — see
    /// <see cref="Models.Capabilities.Studio.StructuredLearningEngramSessionStep"/>.</summary>
    public DbSet<Models.Capabilities.Studio.StructuredLearningEngramSessionStep> StructuredLearningEngramSessionSteps =>
        Set<Models.Capabilities.Studio.StructuredLearningEngramSessionStep>();

    /// <summary>Per-step token usage + elapsed time (2026-08-14) — see
    /// <see cref="Models.Capabilities.Studio.StructuredLearningGenerationUsage"/>.</summary>
    public DbSet<Models.Capabilities.Studio.StructuredLearningGenerationUsage> StructuredLearningGenerationUsages =>
        Set<Models.Capabilities.Studio.StructuredLearningGenerationUsage>();

    /// <summary>Per-turn student runtime usage (Voice/Text "Q&A with
    /// Professor", 2026-10-01) — see
    /// <see cref="Models.Capabilities.Studio.StructuredLearningEngramRuntimeUsage"/>.</summary>
    public DbSet<Models.Capabilities.Studio.StructuredLearningEngramRuntimeUsage> StructuredLearningEngramRuntimeUsages =>
        Set<Models.Capabilities.Studio.StructuredLearningEngramRuntimeUsage>();

    /// <summary>Step 3 output — see <see cref="Models.Capabilities.Studio.StructuredLearningSectionStep"/>.</summary>
    public DbSet<Models.Capabilities.Studio.StructuredLearningSectionStep> StructuredLearningSectionSteps =>
        Set<Models.Capabilities.Studio.StructuredLearningSectionStep>();

    /// <summary>Step 3 DeepDive card illustration metadata — see
    /// <see cref="Models.Capabilities.Studio.StructuredLearningIllustration"/>.</summary>
    public DbSet<Models.Capabilities.Studio.StructuredLearningIllustration> StructuredLearningIllustrations =>
        Set<Models.Capabilities.Studio.StructuredLearningIllustration>();

    /// <summary>Cost ledger for Google Veo video generation — see
    /// <see cref="Models.Capabilities.Studio.StructuredLearningVideoGenerationLog"/>.</summary>
    public DbSet<Models.Capabilities.Studio.StructuredLearningVideoGenerationLog> StructuredLearningVideoGenerationLogs =>
        Set<Models.Capabilities.Studio.StructuredLearningVideoGenerationLog>();

    /// <summary>Real-time Assessment (2026-08-10) — see
    /// <see cref="Models.Capabilities.Studio.StructuredLearningAssessmentRound"/>.</summary>
    public DbSet<Models.Capabilities.Studio.StructuredLearningAssessmentRound> StructuredLearningAssessmentRounds =>
        Set<Models.Capabilities.Studio.StructuredLearningAssessmentRound>();

    public DbSet<Models.Capabilities.Studio.StructuredLearningAssessmentQuestionAttempt> StructuredLearningAssessmentQuestionAttempts =>
        Set<Models.Capabilities.Studio.StructuredLearningAssessmentQuestionAttempt>();

    /// <summary>Real-time Recall (2026-08-10) — see
    /// <see cref="Models.Capabilities.Studio.StructuredLearningRecallAttempt"/>.</summary>
    public DbSet<Models.Capabilities.Studio.StructuredLearningRecallAttempt> StructuredLearningRecallAttempts =>
        Set<Models.Capabilities.Studio.StructuredLearningRecallAttempt>();

    /// <summary>Per-student Recall/Deep Dive runtime state (2026-08-13) — see
    /// <see cref="Models.Capabilities.Studio.StructuredLearningPersonSectionState"/>.</summary>
    public DbSet<Models.Capabilities.Studio.StructuredLearningPersonSectionState> StructuredLearningPersonSectionStates =>
        Set<Models.Capabilities.Studio.StructuredLearningPersonSectionState>();

    /// <summary>Per-student Hypothesis pre-check answers (2026-08-13) — see
    /// <see cref="Models.Capabilities.Studio.StructuredLearningHypothesisResponse"/>.</summary>
    public DbSet<Models.Capabilities.Studio.StructuredLearningHypothesisResponse> StructuredLearningHypothesisResponses =>
        Set<Models.Capabilities.Studio.StructuredLearningHypothesisResponse>();

    /// <summary>"Film Productions" wizard (2026-08-24) — see
    /// <see cref="Models.Capabilities.Studio.FilmProduction"/>.</summary>
    public DbSet<Models.Capabilities.Studio.FilmProduction> FilmProductions =>
        Set<Models.Capabilities.Studio.FilmProduction>();

    public DbSet<Models.Capabilities.Studio.FilmScene> FilmScenes =>
        Set<Models.Capabilities.Studio.FilmScene>();

    /// <summary>Standalone "Video Productions" wizard (2026-09-23) — see
    /// <see cref="Models.Capabilities.Studio.VideoProduction"/>.</summary>
    public DbSet<Models.Capabilities.Studio.VideoProduction> VideoProductions =>
        Set<Models.Capabilities.Studio.VideoProduction>();

    public DbSet<Models.Capabilities.Studio.VideoProductionClip> VideoProductionClips =>
        Set<Models.Capabilities.Studio.VideoProductionClip>();

    /// <summary>Gamification: Immutable record of each earned reward/points entry —
    /// see <see cref="RewardLedgerEntry"/>.</summary>
    public DbSet<RewardLedgerEntry> RewardLedgerEntries =>
        Set<RewardLedgerEntry>();

    /// <summary>Gamification: Per-student summary profile (points, levels, streaks) —
    /// see <see cref="PlayerProfile"/>.</summary>
    public DbSet<PlayerProfile> PlayerProfiles =>
        Set<PlayerProfile>();

    /// <summary>Gamification: Catalog of available badges —
    /// see <see cref="BadgeCatalog"/>.</summary>
    public DbSet<BadgeCatalog> BadgeCatalogs =>
        Set<BadgeCatalog>();

    /// <summary>Gamification: Earned badges per student —
    /// see <see cref="PlayerBadge"/>.</summary>
    public DbSet<PlayerBadge> PlayerBadges =>
        Set<PlayerBadge>();

    /// <summary>Process-to-Learning: Persisted business process manuals —
    /// see <see cref="Models.Processes.ProcessDocumentRecord"/>.</summary>
    public DbSet<Models.Processes.ProcessDocumentRecord> ProcessDocuments =>
        Set<Models.Processes.ProcessDocumentRecord>();

    /// <summary>Process-to-Learning: Chapters or major phases —
    /// see <see cref="Models.Processes.ProcessChapterRecord"/>.</summary>
    public DbSet<Models.Processes.ProcessChapterRecord> ProcessChapters =>
        Set<Models.Processes.ProcessChapterRecord>();

    /// <summary>Process-to-Learning: Individual work steps —
    /// see <see cref="Models.Processes.ProcessStepRecord"/>.</summary>
    public DbSet<Models.Processes.ProcessStepRecord> ProcessSteps =>
        Set<Models.Processes.ProcessStepRecord>();

    /// <summary>Process-to-Learning: Process Training & Skills Matrix items —
    /// see <see cref="Models.Processes.ProcessStepSkillRecord"/>.</summary>
    public DbSet<Models.Processes.ProcessStepSkillRecord> ProcessStepSkills =>
        Set<Models.Processes.ProcessStepSkillRecord>();

    /// <summary>Process-to-Learning: Departments that must follow a process —
    /// see <see cref="Models.Processes.ProcessDocumentDepartment"/>.</summary>
    public DbSet<Models.Processes.ProcessDocumentDepartment> ProcessDocumentDepartments =>
        Set<Models.Processes.ProcessDocumentDepartment>();

    /// <summary>Process-to-Learning: Job Roles that must follow a process —
    /// see <see cref="Models.Processes.ProcessDocumentJobRole"/>.</summary>
    public DbSet<Models.Processes.ProcessDocumentJobRole> ProcessDocumentJobRoles =>
        Set<Models.Processes.ProcessDocumentJobRole>();

    /// <summary>Process-to-Learning: Skill gaps from Step 4 saved as actual process training
    /// requirements, scoped to Departments/Job Roles/company — see
    /// <see cref="Models.Processes.ProcessSkillRequirement"/>.</summary>
    public DbSet<Models.Processes.ProcessSkillRequirement> ProcessSkillRequirements =>
        Set<Models.Processes.ProcessSkillRequirement>();

    /// <summary>Departments scoped to a ProcessSkillRequirement —
    /// see <see cref="Models.Processes.ProcessSkillRequirementDepartment"/>.</summary>
    public DbSet<Models.Processes.ProcessSkillRequirementDepartment> ProcessSkillRequirementDepartments =>
        Set<Models.Processes.ProcessSkillRequirementDepartment>();

    /// <summary>Job Roles scoped to a ProcessSkillRequirement —
    /// see <see cref="Models.Processes.ProcessSkillRequirementJobRole"/>.</summary>
    public DbSet<Models.Processes.ProcessSkillRequirementJobRole> ProcessSkillRequirementJobRoles =>
        Set<Models.Processes.ProcessSkillRequirementJobRole>();

    /// <summary>Culture Library: Reusable organizational culture principles —
    /// see <see cref="CulturePrinciple"/>.</summary>
    public DbSet<CulturePrinciple> CulturePrinciples =>
        Set<CulturePrinciple>();

    /// <summary>Culture Library: Observable behaviors and expectations for culture principles —
    /// see <see cref="CulturePrincipleBehavior"/>.</summary>
    public DbSet<CulturePrincipleBehavior> CulturePrincipleBehaviors =>
        Set<CulturePrincipleBehavior>();

    /// <summary>Enterprise Evolution, Paso 1: change/transformation initiatives —
    /// see <see cref="TransformationInitiative"/>.</summary>
    public DbSet<TransformationInitiative> TransformationInitiatives =>
        Set<TransformationInitiative>();

    /// <summary>Enterprise Evolution reference data: administrative status of a
    /// transformation initiative — see <see cref="TransformationStatusType"/>.</summary>
    public DbSet<TransformationStatusType> TransformationStatusTypes =>
        Set<TransformationStatusType>();

    /// <summary>Enterprise Evolution reference data: lifecycle stage of a
    /// transformation initiative — see <see cref="TransformationLifecycleStageType"/>.</summary>
    public DbSet<TransformationLifecycleStageType> TransformationLifecycleStageTypes =>
        Set<TransformationLifecycleStageType>();

    /// <summary>Enterprise Evolution reference data: organizational priority —
    /// see <see cref="PriorityType"/>.</summary>
    public DbSet<PriorityType> PriorityTypes =>
        Set<PriorityType>();

    /// <summary>Enterprise Evolution reference data: source system of a
    /// transformation initiative record — see <see cref="SourceSystemType"/>.</summary>
    public DbSet<SourceSystemType> SourceSystemTypes =>
        Set<SourceSystemType>();

    /// <summary>Enterprise Evolution, Layer 3.5 (Leadership &amp; Sponsorship): sponsorship
    /// coalition members of a transformation initiative — see <see cref="ChangeSponsor"/>.</summary>
    public DbSet<ChangeSponsor> ChangeSponsors =>
        Set<ChangeSponsor>();

    /// <summary>Enterprise Evolution reference data: coalition role of a sponsor —
    /// see <see cref="SponsorshipRoleType"/>.</summary>
    public DbSet<SponsorshipRoleType> SponsorshipRoleTypes =>
        Set<SponsorshipRoleType>();

    /// <summary>Enterprise Evolution reference data: current engagement state of a
    /// sponsor — see <see cref="SponsorEngagementStatusType"/>.</summary>
    public DbSet<SponsorEngagementStatusType> SponsorEngagementStatusTypes =>
        Set<SponsorEngagementStatusType>();

    /// <summary>Enterprise Evolution, Module 1: immutable versioned narrative content,
    /// one initiative to many versions — see <see cref="ChangeNarrativeVersion"/>.</summary>
    public DbSet<ChangeNarrativeVersion> ChangeNarrativeVersions =>
        Set<ChangeNarrativeVersion>();

    /// <summary>Enterprise Evolution reference data: change narrative version lifecycle —
    /// see <see cref="ChangeNarrativeStatusType"/>.</summary>
    public DbSet<ChangeNarrativeStatusType> ChangeNarrativeStatusTypes =>
        Set<ChangeNarrativeStatusType>();

    /// <summary>Enterprise Evolution reference data: confidence level of narrative information —
    /// see <see cref="InformationConfidenceType"/>.</summary>
    public DbSet<InformationConfidenceType> InformationConfidenceTypes =>
        Set<InformationConfidenceType>();

    /// <summary>Enterprise Evolution, Module 1: one row per included, excluded, or
    /// unresolved scope element of a narrative version — see <see cref="ChangeScope"/>.</summary>
    public DbSet<ChangeScope> ChangeScopes =>
        Set<ChangeScope>();

    /// <summary>Enterprise Evolution reference data: kind of scope element —
    /// see <see cref="ScopeType"/>.</summary>
    public DbSet<ScopeType> ScopeTypes =>
        Set<ScopeType>();

    /// <summary>Enterprise Evolution reference data: in/out/to-be-confirmed —
    /// see <see cref="InclusionType"/>.</summary>
    public DbSet<InclusionType> InclusionTypes =>
        Set<InclusionType>();

    /// <summary>Enterprise Evolution reference data: introduce/modify/replace/etc. —
    /// see <see cref="ScopeChangeType"/>.</summary>
    public DbSet<ScopeChangeType> ScopeChangeTypes =>
        Set<ScopeChangeType>();

    /// <summary>Enterprise Evolution reference data: BPMN swimlane role of the
    /// contributor acting on a change row — see <see cref="ChangeRoleType"/>.</summary>
    public DbSet<ChangeRoleType> ChangeRoleTypes =>
        Set<ChangeRoleType>();

    /// <summary>Enterprise Evolution, Module 1: observable behaviors expected from an
    /// actor and the evidence required to demonstrate readiness — see <see cref="TargetBehavior"/>.</summary>
    public DbSet<TargetBehavior> TargetBehaviors =>
        Set<TargetBehavior>();

    /// <summary>Enterprise Evolution, Module 1: MVP combined outcome/metric/baseline/
    /// target row — see <see cref="OutcomeMetric"/>.</summary>
    public DbSet<OutcomeMetric> OutcomeMetrics =>
        Set<OutcomeMetric>();

    /// <summary>Enterprise Evolution reference data: whether a baseline exists —
    /// see <see cref="BaselineStatusType"/>.</summary>
    public DbSet<BaselineStatusType> BaselineStatusTypes =>
        Set<BaselineStatusType>();

    /// <summary>Enterprise Evolution, Module 1: sponsor/reviewer decisions against
    /// a narrative version — see <see cref="ChangeDecision"/>.</summary>
    public DbSet<ChangeDecision> ChangeDecisions =>
        Set<ChangeDecision>();

    /// <summary>Enterprise Evolution reference data: decision outcome codes —
    /// see <see cref="ChangeDecisionType"/>.</summary>
    public DbSet<ChangeDecisionType> ChangeDecisionTypes =>
        Set<ChangeDecisionType>();

    /// <summary>Enterprise Evolution, Module 1: cataloged evidence artifacts —
    /// see <see cref="HumanOS.EnterpriseEvolution.Evidence.Models.EvidenceItem"/>.</summary>
    public DbSet<HumanOS.EnterpriseEvolution.Evidence.Models.EvidenceItem> EvidenceItems =>
        Set<HumanOS.EnterpriseEvolution.Evidence.Models.EvidenceItem>();

    /// <summary>Enterprise Evolution reference data: evidence artifact kinds —
    /// see <see cref="HumanOS.EnterpriseEvolution.Evidence.Models.EvidenceType"/>.</summary>
    public DbSet<HumanOS.EnterpriseEvolution.Evidence.Models.EvidenceType> EvidenceTypes =>
        Set<HumanOS.EnterpriseEvolution.Evidence.Models.EvidenceType>();

    /// <summary>Enterprise Evolution, shared platform: append-only business
    /// operation audit trail — see
    /// <see cref="HumanOS.EnterpriseEvolution.Audit.Models.AuditEvent"/>.</summary>
    public DbSet<HumanOS.EnterpriseEvolution.Audit.Models.AuditEvent> AuditEvents =>
        Set<HumanOS.EnterpriseEvolution.Audit.Models.AuditEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(HumanOsDbContext).Assembly);
    }
}
