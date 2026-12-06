using System.Text.Json;
using Azure.Identity;
using HumanOS.Agentic.Runtime;
using HumanOS.Agentic.Studio;
using HumanOS.Agents;
using HumanOS.Agents.Studio;
using HumanOS.Data;
using HumanOS.Services;
using HumanOS.Storage;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Agents.AI.Workflows.Checkpointing;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

// Crash diagnostics (2026-07-23): the host process has been observed to die
// silently — no exception ever printed, no WER/Application-Error event, no
// Windows resource-exhaustion event — reliably during the illustration
// image-generation stage (PdfCapabilityGraphPipelineService), even with the
// per-image call already wrapped in try/catch there. If .NET itself sees an
// unhandled exception on ANY thread (including a background/unobserved task
// continuation the normal try/catch never touches), these two events fire
// right before the runtime fail-fasts the process — logging them here is the
// only way to capture what actually killed it next time it happens.
AppDomain.CurrentDomain.UnhandledException += (_, e) =>
{
    try
    {
        File.AppendAllText(
            "fatal-crash.log",
            $"[{DateTime.UtcNow:O}] AppDomain.UnhandledException IsTerminating={e.IsTerminating}{Environment.NewLine}{e.ExceptionObject}{Environment.NewLine}{Environment.NewLine}");
    }
    catch
    {
        // Never let crash logging itself throw.
    }
};
TaskScheduler.UnobservedTaskException += (_, e) =>
{
    try
    {
        File.AppendAllText(
            "fatal-crash.log",
            $"[{DateTime.UtcNow:O}] TaskScheduler.UnobservedTaskException{Environment.NewLine}{e.Exception}{Environment.NewLine}{Environment.NewLine}");
        e.SetObserved();
    }
    catch
    {
        // Never let crash logging itself throw.
    }
};

var host = new HostBuilder()
    .ConfigureFunctionsWorkerDefaults()
    .ConfigureAppConfiguration((context, config) =>
    {
        // ConfigureFunctionsWorkerDefaults() alone does NOT load
        // appsettings.json (isolated worker only auto-loads
        // local.settings.json's "Values" + environment variables) — confirmed
        // 2026-07-23 via a real bug: AgentPricing:Models:* rates in
        // appsettings.json were silently never applied, TokenCostEstimator
        // always fell back to its hardcoded defaults. Explicitly add it here.
        config.AddJsonFile("appsettings.json", optional: true, reloadOnChange: false);
        config.AddJsonFile($"appsettings.{context.HostingEnvironment.EnvironmentName}.json", optional: true, reloadOnChange: false);
        config.AddEnvironmentVariables();
    })
    .ConfigureServices(services =>
    {
        services.AddHttpClient();
        services.AddOptions<EntraInvitationOptions>()
            .BindConfiguration(EntraInvitationOptions.SectionName);

        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("APPLICATIONINSIGHTS_CONNECTION_STRING")) ||
            !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("APPINSIGHTS_INSTRUMENTATIONKEY")))
        {
            services.AddApplicationInsightsTelemetryWorkerService();
        }

        var connectionString =
            Environment.GetEnvironmentVariable("HumanOSDatabase");

        if (!string.IsNullOrEmpty(connectionString))
        {
            // Registered via AddDbContextFactory (Singleton-safe) rather than
            // AddDbContext, so the Singleton CapabilityCreationOrchestrator can
            // inject IDbContextFactory<HumanOsDbContext> directly and create
            // short-lived DbContext instances on demand (PublishExecutor)
            // without a captive-dependency violation. AddDbContext would ALSO
            // register DbContextOptions<HumanOsDbContext> as Scoped, which a
            // Singleton IDbContextFactory<HumanOsDbContext> cannot consume —
            // confirmed via a real DI-validation startup failure. The
            // AddScoped<HumanOsDbContext> below keeps every existing Scoped
            // service (TenantService, PersonService, etc.) working exactly as
            // before, just resolving through the factory internally.
            services.AddDbContextFactory<HumanOsDbContext>(options =>
            {
                // For debugging - use connection string directly without token
                // TODO: Implement lazy token loading
                options.UseSqlServer(
                    connectionString,
                    sqlOptions =>
                    {
                        sqlOptions.EnableRetryOnFailure(
                            maxRetryCount: 5,
                            maxRetryDelay: TimeSpan.FromSeconds(10),
                            errorNumbersToAdd: null);
                    });
            });

            services.AddScoped(sp =>
                sp.GetRequiredService<IDbContextFactory<HumanOsDbContext>>().CreateDbContext());
        }

        services.AddScoped<TenantService>();
        services.AddScoped<HumanOS.Services.TenantQuotaService>();
        services.AddScoped<PersonService>();
        services.AddSingleton<EntraInvitationProvisioningService>();
        services.AddScoped<TenantInvitationService>();
        services.AddScoped<DepartmentService>();
        services.AddScoped<HumanOS.Services.EnterpriseEvolution.TransformationInitiativeService>();
        services.AddScoped<HumanOS.Services.EnterpriseEvolution.ChangeNarrativeVersionService>();
        services.AddScoped<HumanOS.Services.EnterpriseEvolution.ChangeScopeService>();
        services.AddScoped<HumanOS.Services.EnterpriseEvolution.ChangeItemService>();
        services.AddScoped<HumanOS.Services.EnterpriseEvolution.ChangeImpactService>();
        services.AddScoped<HumanOS.Services.EnterpriseEvolution.TargetBehaviorService>();
        services.AddScoped<HumanOS.Services.EnterpriseEvolution.RoleCardService>();
        services.AddScoped<HumanOS.Services.EnterpriseEvolution.RoleCommunicationService>();
        services.AddSingleton<HumanOS.Agents.EnterpriseEvolution.RoleMotivationContextAgent>();
        services.AddScoped<HumanOS.Services.EnterpriseEvolution.RoleMotivationService>();
        services.AddScoped<HumanOS.Services.EnterpriseEvolution.CapabilityBuildingService>();
        services.AddScoped<HumanOS.Services.EnterpriseEvolution.ChangeCultureContextService>();
        services.AddScoped<HumanOS.Services.EnterpriseEvolution.ProjectPlanningService>();
        services.AddScoped<HumanOS.Services.EnterpriseEvolution.OutcomeMetricService>();
        services.AddScoped<HumanOS.Services.EnterpriseEvolution.AdoptionPlanService>();
        services.AddScoped<HumanOS.Services.EnterpriseEvolution.MetricEvidencePlanService>();
        services.AddScoped<HumanOS.Services.EnterpriseEvolution.ChangeDecisionReviewService>();
        services.AddScoped<HumanOS.Services.EnterpriseEvolution.EnterpriseEvolutionJourneyPdfService>();
        services.AddScoped<JobRoleService>();
        services.AddScoped<SkillService>();
        services.AddScoped<HumanOS.Services.Family.FamilyCapabilityService>();
        services.AddScoped<ResponsibilityService>();
        services.AddScoped<CertificationService>();
        services.AddScoped<ToolService>();
        services.AddScoped<PersonProfileService>();
        services.AddScoped<PersonAcademicPreferencesService>();
        services.AddScoped<GrowthPlanService>();
        services.AddScoped<CapabilityEnrollmentService>();
        services.AddScoped<GrowWithUsSavedSearchService>();
        services.AddScoped<ContentRecommendationService>();
        services.AddScoped<StructuredLearningDocumentEnrollmentService>();
        services.AddScoped<HumanProfileService>();
        services.AddScoped<HumanStateService>();
        services.AddScoped<LanguageService>();
        services.AddScoped<CapabilityDomainService>();
        services.AddScoped<SubjectService>();
        services.AddScoped<CapabilityGraphPersistenceService>();
        services.AddScoped<NodeExperienceBlueprintPersistenceService>();
        services.AddScoped<BlueprintValidationPersistenceService>();
        services.AddScoped<InstructorRuntimeOrchestrator>();
        services.AddScoped<AssessmentEvaluator>();
        services.AddScoped<AdaptiveAssessmentEngine>();
        services.AddScoped<BlueprintReviewService>();
        services.AddScoped<TutorService>();
        services.AddScoped<ProductionEvaluationService>();
        services.AddScoped<SessionRecoveryEngine>();
        services.AddScoped<GraphProgressionEngine>();
        services.AddScoped<CapabilityService>();
        services.AddScoped<PersonCapabilityService>();
        services.AddScoped<ProgramService>();
        services.AddScoped<ProgramEnrollmentService>();
        services.AddScoped<CapabilityCostService>();
        services.AddScoped<StructuredLearningCostService>();
        services.AddScoped<HumanOS.Storage.ProgramLogoStorageService>();
        services.AddScoped<HumanOS.Storage.TenantLogoStorageService>();
        services.AddScoped<HumanOS.Storage.PersonProfilePhotoStorageService>();
        services.AddScoped<HumanOS.Services.TenantDeletionService>();
        services.AddScoped<HumanOS.Services.TenantDashboardStatsService>();
        services.AddScoped<HumanOS.Services.TenantCoursesService>();
        services.AddScoped<HumanOS.Services.TenantCourseMediaBreakdownService>();
        services.AddScoped<HumanOS.Services.TenantCourseTotalsService>();
        services.AddScoped<HumanOS.Services.PlatformUsageDashboardService>();
        services.AddScoped<HumanOS.Services.TenantMonthlyCostService>();
        services.AddScoped<HumanOS.Services.TenantLabCostsService>();
        services.AddScoped<HumanOS.Services.TenantLabVoiceCostService>();
        services.AddScoped<HumanOS.Services.TenantLabEvaluationCostService>();
        services.AddScoped<HumanOS.Services.TenantBuddyUsageService>();
        services.AddScoped<HumanOS.Services.StructuredLearningCourseSummaryService>();
        services.AddScoped<GoalService>();
        services.AddScoped<MotivationService>();
        services.AddScoped<ProjectService>();
        services.AddScoped<PracticeService>();
        services.AddScoped<RecallService>();
        services.AddScoped<EvidenceService>();
        services.AddScoped<AssessmentService>();
        services.AddScoped<TranslationService>();
        services.AddScoped<RoleDocumentStorageService>();
        services.AddScoped<CapabilityMaterialStorageService>();
        services.AddScoped<HumanOS.Storage.SkillDocumentStorageService>();
        services.AddScoped<JobDescriptionExtractionAgent>();
        // Singleton (2026-11-12, was Scoped): only depends on IConfiguration
        // (builds its own BlobServiceClient, no DbContext/per-request state),
        // so it's safe as a Singleton — needed so the also-Singleton
        // StructuredLearningChapterDesignService below can inject it directly
        // without a DI "cannot consume scoped from singleton" failure.
        services.AddSingleton<HumanOS.Storage.CapabilityGraphIllustrationStorageService>();
        // Per-chapter/module logo + image-style overrides (2026-11-12) — uses
        // IDbContextFactory internally (own short-lived DbContexts), same
        // rationale as StructuredLearningSectionAdditionService below, so a
        // Singleton registration is safe.
        services.AddSingleton<StructuredLearningChapterDesignService>();
        // Enterprise console "Importar organigrama (IA)" (2026-07-31) —
        // singleton, same rationale as every other Studio agent (no
        // per-request state; holds only a configured AIAgent instance).
        services.AddSingleton<OrgChartExtractionAgent>();
        services.AddScoped<OrgChartImportService>();
        // Roles y Puestos "Generar con IA" (2026-07-31) — drafts/improves a JobRole's
        // full description from real company/department/title context, using a genuine
        // Tools (function-calling) search_similar_job_roles call — see
        // JobRoleDescriptionAgent's doc comment for why this is the one agent in this
        // codebase with a real AITool instead of Harness. Singleton, same rationale as
        // OrgChartExtractionAgent above (no per-request state; only holds a configured
        // AzureOpenAIClient — its AIAgent wrapper and tools are rebuilt per request).
        services.AddSingleton<HumanOS.Agents.JobRoleDescriptionAgent>();

        // Enterprise console "Personal" employee dashboard — "Extraer con IA" from a
        // pasted résumé/CV (2026-07-31). Purely extractive, no tools (see
        // ResumeExtractionAgent's doc comment for why it differs from
        // JobRoleDescriptionAgent). Singleton, same rationale as every other
        // Studio/agent-framework agent (no per-request state).
        services.AddSingleton<HumanOS.Agents.ResumeExtractionAgent>();
        services.AddScoped<PersonResumeService>();

        // "CQI Workspace" (HermanScience) — extracts structured cognitive/
        // behavioral profiling insights from an uploaded CQI assessment
        // report PDF. Singleton, same rationale as every other
        // Studio/agent-framework agent (no per-request state).
        services.AddSingleton<HumanOS.Agents.CqiReportExtractionAgent>();
        services.AddScoped<PersonCqiProfileService>();

        // Enterprise console "Rutas de Carrera" — per-employee AI career
        // development plan (2026-08-01): compares a person's résumé skills
        // against their JobRole's required skills and recommends real
        // catalog Programs to close the gap. Singleton, same rationale as
        // every other Studio/agent-framework agent (no per-request state).
        services.AddSingleton<HumanOS.Agents.CareerDevelopmentPlanAgent>();
        services.AddScoped<PersonCareerPlanService>();

        // "Grow With Us" → Advance Your Knowledge growth-plan agent
        // (2026-09-27): given a free-text prompt plus the person's role/
        // résumé/completed courses, searches the internet (WebGroundingService)
        // and asks the LLM for suggested courses/papers/news. Singleton,
        // same rationale as every other Studio/agent-framework agent.
        services.AddSingleton<HumanOS.Agents.GrowWithUsPlanAgent>();

        // "Recomienda contenido relevante" agent (2026-09-29): recommends content based on
        // tastes/interests/performance/learning trends, grounded in WebGroundingSearchService.
        services.AddSingleton<HumanOS.Agents.ContentRecommendationAgent>();

        // Employee SMART Objective Recommendation Agent (Microsoft Agent Framework) —
        // Recommends individual SMART objectives and selects role skills based on aligned
        // department objectives and job role competencies.
        services.AddSingleton<HumanOS.Agents.SmartObjectiveRecommendationAgent>();

        // Enterprise Evolution agentic layer (Nine-Layer Change Framework Agent
        // Orchestration Layer): TransformationOrchestratorAgent delegates per wizard
        // step to a scoped sub-agent (NarrativeArchitectAgent for Step 2,
        // ProcessRoleImpactAgent for Step 3).
        services.AddSingleton<HumanOS.Agents.EnterpriseEvolution.NarrativeArchitectAgent>();
        services.AddSingleton<HumanOS.Agents.EnterpriseEvolution.ProcessRoleImpactAgent>();
        services.AddSingleton<HumanOS.Agents.EnterpriseEvolution.ChangeDiscoveryAgent>();
        services.AddSingleton<HumanOS.Agents.EnterpriseEvolution.ScopeImpactAnalysisAgent>();
        services.AddSingleton<HumanOS.Agents.EnterpriseEvolution.RoleBehaviorAnalysisAgent>();
        services.AddSingleton<HumanOS.Agents.EnterpriseEvolution.SuccessMetricsAnalysisAgent>();
        services.AddSingleton<HumanOS.Agents.EnterpriseEvolution.MeasurementEvidencePlanAnalysisAgent>();
        // Generic AI before/after comparison for any Project Action Item step
        // (e.g. original vs. updated process document) — Gap Analysis feature.
        services.AddSingleton<HumanOS.Agents.EnterpriseEvolution.GapAnalysisAgent>();
        // Culture Agent (Step 2: Culture) — suggests at most 3 existing, Approved
        // Culture Library principles relevant to the current initiative's Change
        // Narrative. Never invents, auto-creates, or auto-approves principles.
        services.AddSingleton<HumanOS.Agents.EnterpriseEvolution.CultureAgent>();
        services.AddSingleton<HumanOS.Agents.EnterpriseEvolution.ProjectPlanningAgent>();
        services.AddSingleton<HumanOS.Agents.EnterpriseEvolution.RoleCardDraftAgent>();
        services.AddSingleton<HumanOS.Agents.EnterpriseEvolution.CapabilityMapperAgent>();
        services.AddSingleton<HumanOS.Agents.EnterpriseEvolution.TransformationOrchestratorAgent>();

        // Employee professional profile consolidation service for AI scoring
        services.AddScoped<EmployeeScoringProfileService>();
        services.AddScoped<ILearnerContextBuilder, LearnerContextBuilder>();
        // Buddy (2026-09-22) — main-page voice companion grounded in the
        // employee's own profile/skills/CQI/objectives/achievements.
        services.AddScoped<BuddyContextBuilder>();
        services.AddScoped<BuddyAgentService>();
        services.AddSingleton<HumanOS.Agents.TecContigoAgent>();
        services.AddScoped<TecContigoContextBuilder>();

        // "Mientras estudias" learning-experience design agent (2026-09-28) — distinct
        // from TecContigoAgent's general chat: designs a full catalog+external plan and
        // notifies the Tec by email when a student requests a non-catalog course.
        services.AddSingleton<HumanOS.Agents.TecMileniumAgent>();
        services.AddScoped<TecMileniumContextBuilder>();
        services.AddSingleton<TecMileniumNotificationEmailService>();

        // "Practica y refuerza" (2026-09-28) — on-demand AI reinforcement exercises for
        // already-completed courses, graded + gamified via the existing reward ledger.
        services.AddSingleton<HumanOS.Agents.TecPracticeAgent>();
        services.AddScoped<TecPracticeService>();


        services.AddSingleton<HumanOS.Agents.EngramImpactScoringAgent>();
        services.AddScoped<EngramImpactScorePersistenceService>();
        services.AddScoped<EngramImpactOrchestrator>();
        services.AddScoped<RewardEngineService>();
        services.AddScoped<StreakService>();
        services.AddScoped<BadgeService>();
        services.AddScoped<ReviewQueueService>();
        services.AddScoped<GamificationOrchestrator>();

        // Growth Plan Step 3 ("Planeemos Juntos tu Desarrollo", merged
        // Steps 3+4, 2026-07-22): recommends a Program or individual
        // Capabilities from a free-text goal, scoped to the person's
        // Step 1 Subjects. Singleton, same rationale as the Studio
        // pipeline agents below (no per-request state).
        services.AddSingleton<GrowthPathRecommenderAgent>();

        // Human OS Studio — capability-creation pipeline agents (Microsoft
        // Agent Framework, ChatClientAgents with structured output; see
        // /memories/repo/humanstudio-multiagent-vision.md). Singleton: they
        // hold no per-request state, and CapabilityCreationOrchestrator (also
        // a singleton, since it keeps in-memory runs alive across HTTP calls)
        // depends on them directly.
        services.AddSingleton<CuradorAgent>();
        services.AddSingleton<TocExtractionAgent>();
        services.AddSingleton<HumanOS.Agents.Studio.OutlineTitleRefinementAgent>();
        services.AddSingleton<HumanOS.Agents.Studio.EngramRelevanceRerankerAgent>();
        services.AddSingleton<HumanOS.Agents.Studio.SectionContentExpansionAgent>();
        // "Course Structure Optimizer" (2026-12-01) — see
        // StructuredLearningCourseOptimizerAgent's own doc comment.
        services.AddSingleton<HumanOS.Agents.Studio.StructuredLearningCourseOptimizerAgent>();
        services.AddSingleton<ArquitectoAgent>();
        services.AddSingleton<GraphArchitectAgent>();
        // Studio "professor" tool (2026-07-24): designs ONE new node to be
        // inserted into an already-published CapabilityGraph from a
        // free-text prompt — see AddCapabilityGraphNodeFunction. Same
        // Singleton rationale as every other Studio agent (no per-request
        // state).
        services.AddSingleton<HumanOS.Agents.Studio.GraphNodeAdditionAgent>();
        services.AddSingleton<HumanOS.Agents.Studio.DocumentContextAgent>();
        services.AddSingleton<GraphIllustrationImageService>();
        services.AddSingleton<HumanOS.Agents.Studio.EngramImprovementAgent>();
        // Deterministic (non-AI) coordinate-plane diagram renderer
        // (2026-07-25) — used instead of GraphIllustrationImageService
        // whenever an illustration prompt is a precise math/geometry graph
        // (circle/line/parabola/points) that a generative image model can't
        // guarantee pixel-accurate coordinates for. See
        // Services/MathDiagramRenderService.cs's doc comment.
        services.AddSingleton<HumanOS.Services.MathDiagramRenderService>();
        // Deterministic SkiaSharp "Powered by EngramsIQ™" brand-mark overlay
        // stamped onto every Static Recall card illustration (2026-10-28) —
        // see Services/RecallCardWatermarkService.cs's doc comment.
        services.AddSingleton<HumanOS.Services.RecallCardWatermarkService>();
        services.AddSingleton<ExperienceDesignerAgent>();
        // Generates a real illustration per ExampleCard of the optional
        // Examples step (2026-07-29), upgrading the original emoji-only
        // cards. Singleton, same rationale as GraphIllustrationImageService
        // (no per-request state; builds its own storage-service instance).
        services.AddSingleton<HumanOS.Services.ExampleCardIllustrationService>();
        services.AddSingleton<BlueprintValidatorAgent>();
        services.AddSingleton<HumanOS.Agents.Studio.BlueprintStepEditorAgent>();
        // Deep Dive card-by-card review edits (2026-07-30) — see
        // Agents/Studio/ExampleCardEditorAgent.cs's doc comment for why this
        // is a SEPARATE agent from BlueprintStepEditorAgent (which has no
        // concept of ExampleCards at all).
        services.AddSingleton<HumanOS.Agents.Studio.ExampleCardEditorAgent>();
        services.AddSingleton<HumanOS.Agents.Studio.WebGroundingService>();
        services.AddSingleton<InstructorAgent>();
        services.AddSingleton<MetricoAgent>();
        services.AddSingleton<ExperienciaAgent>();
        services.AddSingleton<CapabilityEmbeddingService>();
        services.AddSingleton<CapabilityCreationOrchestrator>();

        // Per-node RAG index for the V2 Graph/Blueprint pipeline (2026-07-20,
        // see /memories/repo/tutor-document-wide-context-gap.md) — lets the
        // Tutor answer cross-node factual questions at runtime. Singleton,
        // same rationale as CapabilityEmbeddingService (no per-request
        // state; reused by the PDF pipeline, KnowledgeExpansionService, and
        // TutorService).
        services.AddSingleton<NodeKnowledgeIndexService>();

        // V2 "PDF → CapabilityGraph" pipeline (2026-07-19): uploads a real
        // PDF directly and turns it into a fully persisted CapabilityGraph
        // + per-node Memory Paradox blueprints, reusing the Studio agents
        // above. Singleton, same rationale as CapabilityCreationOrchestrator
        // (keeps in-memory runs alive across HTTP calls) — see
        // /memories/repo/humanstudio-multiagent-vision.md.
        services.AddSingleton<HumanOS.Agents.Studio.IdeaToDocumentAgent>();
        // "Ficha Técnica Académica" generator (2026-12-01) — institutional
        // Tecnológico de Monterrey-style document for an already-built
        // Structured Learning course; see GenerateStructuredLearningFichaTecnicaFunction.
        services.AddSingleton<HumanOS.Agents.Studio.StructuredLearningFichaTecnicaAgent>();
        services.AddSingleton<HumanOS.Agents.Studio.StructuredLearningFichaTecnicaFieldSuggestionAgent>();
        services.AddSingleton<HumanOS.Agents.Family.FamilyCurriculumAgent>();
        services.AddSingleton<HumanOS.Agents.Family.ProfesorExpertAgent>();
        services.AddSingleton<HumanOS.Agents.Family.SubjectCapabilityRecommenderAgent>();
        // Describes embedded page images (scanned pages, diagrams, photos)
        // in detailed text so image-only/image-heavy PDF pages still reach
        // Curador/GraphArchitect with real content (2026-07-23) — see
        // /memories/repo/pdf-to-capability-graph-v2-pipeline.md.
        services.AddSingleton<HumanOS.Agents.Studio.PdfImageDescriptionAgent>();
        // Decides which process step(s) a page image genuinely illustrates when a page
        // is shared by multiple steps (2026-11-02) — used by
        // ProcessDocumentPipelineService.AttachStepImagesAsync to refine the page-level
        // image-to-step association with real vision-based matching.
        services.AddSingleton<HumanOS.Agents.Studio.ProcessImageStepMatcherAgent>();
        // Caches extraction (text + described images) by content hash so a
        // real run doesn't re-describe images already described during the
        // Paso 5 preview of the SAME upload (2026-08-05) — see
        // PdfContentExtractionService's doc comment.
        services.AddMemoryCache();
        services.AddSingleton<PdfContentExtractionService>();
        services.AddSingleton<PdfCapabilityGraphPipelineService>();
        services.AddSingleton<PdfCapabilityGraphOrchestrator>();

        // Traditional-course pipeline (2026-08-09) — Studio's second,
        // simpler course-creation method: linear Chapters -> Lessons made
        // of reading Cards (no Recall/Production), ending each chapter with
        // ONE deterministic multiple-choice exam. Reuses every extraction/
        // grounding/illustration agent above; only LessonCardAgent/
        // ChapterExamAgent are new. Same Singleton rationale as the Graph
        // pipeline above (keeps in-memory runs alive across HTTP calls).
        services.AddSingleton<HumanOS.Agents.Studio.LessonCardAgent>();
        services.AddSingleton<HumanOS.Agents.Studio.ChapterExamAgent>();
        services.AddSingleton<TraditionalCoursePipelineService>();
        services.AddSingleton<TraditionalCoursePipelineOrchestrator>();

        // Structured Learning Document pipeline (2026-08-10) — Studio's
        // THIRD course-creation method, Step 1/2 only so far: deterministic
        // (no-LLM-generation) Chapter->Section extraction with a semantic
        // embedding per section, for content whose own TOC/index should be
        // walked as-is rather than turned into a concept/skill graph (e.g.
        // policy/compliance documents). Reuses PdfContentExtractionService/
        // DocumentChapterSplitter/CapabilityEmbeddingService as-is; brand
        // new persistence + its own separate in-memory run slot — never
        // touches the Graph or Traditional pipelines above.
        services.AddSingleton<StructuredLearningExtractionService>();
        services.AddSingleton<HumanOS.Services.VideoLearning.VideoStructuredLearningIngestionService>();
        services.AddSingleton<HumanOS.Services.VideoLearning.VideoStructuredLearningPedagogyOrchestrator>();
        services.AddSingleton<StructuredLearningExtractionOrchestrator>();

        // Work Step Learning Assignment (Step 1-8: Ingestion, Step Requirements, Catalog Search, Engram Selection, Coverage, Content Gap Drafts, Step Assignment & Employee Personalization)
        services.AddSingleton<IProcessDocumentStorageService, ProcessDocumentStorageService>();
        services.AddSingleton<HumanOS.Services.ProcessDocuments.IProcessDocumentExtractionService, HumanOS.Services.ProcessDocuments.ProcessDocumentExtractionService>();
        services.AddSingleton<HumanOS.Services.ProcessDocuments.ProcessDocumentPipelineService>();
        services.AddSingleton<HumanOS.Services.ProcessDocuments.ProcessDocumentOrchestrator>();
        services.AddSingleton<HumanOS.Services.ProcessDocuments.IWorkStepRequirementsAnalyzer, HumanOS.Services.ProcessDocuments.WorkStepRequirementsAnalyzer>();
        // Phase B: lazy, one-step-at-a-time business-requirements analysis (role/systems/trigger/business rules/
        // exceptions), fed by the SourceContent captured in Phase A's fast index extraction.
        services.AddSingleton<HumanOS.Services.ProcessDocuments.IStepBusinessRequirementsAnalyzer, HumanOS.Services.ProcessDocuments.StepBusinessRequirementsAnalyzer>();
        // "Mega reto": re-upload a new version of an already-approved process document, AI-diff the
        // re-extracted structure against the current one (matched by meaning, not step number), and let
        // the user review/apply changes before re-approving. See ProcessVersionDiffService's doc comment.
        services.AddSingleton<HumanOS.Services.ProcessDocuments.IProcessVersionDiffService, HumanOS.Services.ProcessDocuments.ProcessVersionDiffService>();
        // Engram update-impact wizard, layer 3 (LLM arbiter): used only for the pairs that title-match +
        // vector-similarity (layers 1-2) couldn't confidently classify. See its doc comment.
        services.AddSingleton<HumanOS.Services.ProcessDocuments.IProcessEngramUpdateArbiterService, HumanOS.Services.ProcessDocuments.ProcessEngramUpdateArbiterService>();
        // Consolidated whole-process learning recommendation (2026-08-xx): replaces the per-step
        // "Analyze All Steps" loop in Step 3 of the wizard with ONE call that analyzes every chapter/step
        // together and returns one de-duplicated set of skill gaps with real internet courses
        // (via WebGroundingService). See ProcessWideLearningRecommendationAnalyzer's doc comment.
        services.AddSingleton<HumanOS.Services.ProcessDocuments.IProcessWideLearningRecommendationAnalyzer, HumanOS.Services.ProcessDocuments.ProcessWideLearningRecommendationAnalyzer>();
        services.AddSingleton<HumanOS.Services.ProcessDocuments.CourseOutlineService>();
        services.AddSingleton<HumanOS.Services.ProcessDocuments.IEngramStudioCatalogService, HumanOS.Services.ProcessDocuments.EngramStudioCatalogService>();
        services.AddSingleton<HumanOS.Services.ProcessDocuments.IEngramStudioClassCandidateFinder, HumanOS.Services.ProcessDocuments.EngramStudioClassCandidateFinder>();
        services.AddSingleton<HumanOS.Services.ProcessDocuments.IEngramStudioEngramSelector, HumanOS.Services.ProcessDocuments.EngramStudioEngramSelector>();
        services.AddSingleton<HumanOS.Services.ProcessDocuments.ILearningContentCoverageAnalyzer, HumanOS.Services.ProcessDocuments.LearningContentCoverageAnalyzer>();
        services.AddSingleton<HumanOS.Services.ProcessDocuments.ILearningContentGapDraftGenerator, HumanOS.Services.ProcessDocuments.LearningContentGapDraftGenerator>();
        services.AddSingleton<HumanOS.Services.ProcessDocuments.IStepLearningAssignmentGenerator, HumanOS.Services.ProcessDocuments.StepLearningAssignmentGenerator>();
        services.AddSingleton<HumanOS.Services.ProcessDocuments.IEmployeeStepLearningAssignmentService, HumanOS.Services.ProcessDocuments.EmployeeStepLearningAssignmentService>();

        // Knowledge Graph (2026-08-14) — entity extraction + entity-to-
        // engram linking, chained automatically at the end of Step 2 (see
        // StructuredLearningExtractionService.GenerateKnowledgeGraphAsync).
        // Singleton (uses IDbContextFactory internally, same as every other
        // Structured Learning service above).
        services.AddSingleton<HumanOS.Agents.Studio.StructuredLearningEntityExtractionAgent>();
        services.AddSingleton<StructuredLearningGenerationUsageService>();
        services.AddSingleton<StructuredLearningEntityExtractionService>();
        services.AddSingleton<StructuredLearningKnowledgeRetrievalService>();

        // AI Agents chat window (2026-08-18) — /ai-agents/:subject/:topic
        // free-form Q&A tutor grounded in the Knowledge Graph retrieval
        // package above. Singleton, same rationale as every other Studio
        // agent (no per-request state).
        services.AddSingleton<HumanOS.Agents.Studio.StructuredLearningTutorAgent>();
        services.AddSingleton<StructuredLearningChatService>();

        // "Q&A with Professor" text tab (2026-10-01) — cheap, non-voice
        // sibling of the Realtime voice professor, same section content +
        // LEARNER CONTEXT grounding (see PostStructuredLearningQaChatFunction).
        services.AddSingleton<HumanOS.Agents.Studio.StructuredLearningQaProfessorAgent>();
        services.AddScoped<StructuredLearningQaProfessorChatService>();

        // "Ask about this image" text chat (2026-11-13) — focused Q&A agent
        // scoped to one attached image's own AI explanation + citations,
        // with the full Engram text as secondary context (see
        // StructuredLearningImageQaChatService / PostStructuredLearningImageQaChatFunction).
        services.AddSingleton<HumanOS.Agents.Studio.ImageQaProfessorAgent>();
        services.AddScoped<StructuredLearningImageQaChatService>();
        services.AddScoped<StructuredLearningEngramUsageService>();
        services.AddScoped<StructuredLearningEngramSessionService>();
        services.AddScoped<StructuredLearningEngramStatsService>();

        // Master de Clases de Entidad (2026-08-14, Fase 1) — plain catalog
        // CRUD only, not yet wired into extraction (see the service's own
        // doc comment for the staged rollout plan).
        services.AddSingleton<StructuredLearningEntityClassService>();
        services.AddSingleton<StructuredLearningTopicService>();

        // Master de Clases de Arista (2026-08-15, Fase 3) — same pattern
        // as above, for reusable relationship labels/categories.
        services.AddSingleton<StructuredLearningRelationshipClassService>();

        // Document Type Detection Engine (2026-08-17, Paso 1) — deterministic,
        // no LLM/embeddings; runs BEFORE chapter/engram extraction to decide
        // which extraction strategy a document should use downstream. Each
        // IDocumentClassifier is stateless/pure, registered individually so
        // DocumentClassificationEngine (which takes IEnumerable<IDocumentClassifier>)
        // resolves every one of them automatically.
        services.AddSingleton<HumanOS.Services.DocumentClassification.IDocumentClassifier,
            HumanOS.Services.DocumentClassification.Classifiers.ContractClassifier>();
        services.AddSingleton<HumanOS.Services.DocumentClassification.IDocumentClassifier,
            HumanOS.Services.DocumentClassification.Classifiers.LawClassifier>();
        services.AddSingleton<HumanOS.Services.DocumentClassification.IDocumentClassifier,
            HumanOS.Services.DocumentClassification.Classifiers.PolicyClassifier>();
        services.AddSingleton<HumanOS.Services.DocumentClassification.IDocumentClassifier,
            HumanOS.Services.DocumentClassification.Classifiers.ProcedureClassifier>();
        services.AddSingleton<HumanOS.Services.DocumentClassification.IDocumentClassifier,
            HumanOS.Services.DocumentClassification.Classifiers.AcademicWithIndexClassifier>();
        services.AddSingleton<HumanOS.Services.DocumentClassification.IDocumentClassifier,
            HumanOS.Services.DocumentClassification.Classifiers.AcademicNarrativeClassifier>();
        services.AddSingleton<HumanOS.Services.DocumentClassification.IDocumentClassifier,
            HumanOS.Services.DocumentClassification.Classifiers.ResearchPaperClassifier>();
        services.AddSingleton<HumanOS.Services.DocumentClassification.DocumentClassificationEngine>();

        // Knowledge Graph edges (2026-08-14) — relationship extraction
        // between entities already linked to the same section; must be
        // registered after StructuredLearningEntityExtractionService above
        // since it depends on that step having already run for a section.
        services.AddSingleton<HumanOS.Agents.Studio.StructuredLearningConnectionExtractionAgent>();
        services.AddSingleton<HumanOS.Agents.Studio.StructuredLearningKnowledgeFactGenerationAgent>();
        services.AddSingleton<StructuredLearningConnectionExtractionService>();
        services.AddSingleton<StructuredLearningKnowledgeFactGenerationService>();

        // Step 3 (2026-08-10) — designs the 6-step pedagogical sequence for
        // ONE section at a time, grounded ONLY in that section's own text.
        services.AddSingleton<HumanOS.Agents.Studio.StructuredLearningSectionDesignerAgent>();

        // (2026-11-25) Post-generation fidelity/coverage auditor — compares
        // the approved source text against the full generated Engram and
        // flags omissions/contradictions the structural evaluator can't see.
        services.AddSingleton<HumanOS.Agents.Studio.StructuredLearningFidelityAuditorAgent>();
        services.AddSingleton<StructuredLearningPedagogyService>();
        services.AddSingleton<StructuredLearningPedagogyOrchestrator>();

        // (2026-12-03) Deploy-step "Studio course impact" follow-up: classifies every current
        // Engram of a process-sourced course against an already-generated Gap Analysis' detected
        // changes (Unchanged/Modified/Removed) and proposes brand-new Engrams for Added content
        // with no existing match — a preview only, never applied automatically.
        services.AddSingleton<HumanOS.Agents.Studio.StructuredLearningEngramGapRestructureAgent>();
        services.AddSingleton<HumanOS.Services.ProcessDocuments.ProcessEngramGenerationService>();

        // Google Veo video generation for physical/gestural Learn content
        // (2026-08-21) — mirrors GraphIllustrationImageService's Singleton
        // rationale (stateless, only needs config + a shared HttpClient).
        services.AddSingleton<GoogleVeoVideoService>();
        services.AddSingleton<GoogleOmniFlashVideoService>();
        services.AddSingleton<KlingVideoService>();
        services.AddSingleton<StructuredLearningVideoOrchestrator>();

        // Real-time Recall/Assessment (2026-08-10) — replaces the earlier
        // design where the section designer above baked a FIXED list of
        // Recall items/Assessment questions once at generation time (same
        // static content shown to every student, every time). Mirrors the
        // proven Graph/Memory Paradox pattern (AdaptiveAssessmentAgent/
        // TutorAgentV2 + RecallLoopGate) — see StructuredLearningAssessmentEngine.cs/
        // StructuredLearningRecallEngine.cs doc comments. Agents singleton
        // (no per-request state, same as every other agent); engines
        // scoped (take a DbContext per call, same as AdaptiveAssessmentEngine/
        // TutorService above).
        services.AddSingleton<HumanOS.Agents.Studio.StructuredLearningAssessmentAgent>();
        services.AddSingleton<HumanOS.Agents.Studio.StructuredLearningRecallAgent>();

        // Film Productions wizard (2026-08-24) — reuses GraphIllustrationImageService
        // and CapabilityGraphIllustrationStorageService (already registered above).
        services.AddSingleton<HumanOS.Agents.Studio.FilmSceneContentAgent>();
        services.AddSingleton<HumanOS.Agents.Studio.FilmScriptBreakdownAgent>();
        // Scoped (not Singleton like other orchestrators): depends on the
        // Scoped CapabilityGraphIllustrationStorageService, and this host
        // has DI scope validation enabled, unlike whatever allowed
        // StructuredLearningVideoOrchestrator's same Singleton->Scoped
        // dependency to slip through.
        services.AddScoped<HumanOS.Services.FilmProductionOrchestrator>();
        // Fase 2 (2026-08-24) — per-scene review/edit video generation via
        // Gemini Omni Flash image-to-video. Same Scoped rationale as above.
        services.AddScoped<HumanOS.Services.FilmProductionVideoOrchestrator>();
        // Standalone "Video Productions" module (2026-09-23) — deliberately
        // independent from FilmProductionOrchestrator (no per-scene image
        // agent step): text prompt straight to Veo/Omni Flash video. Scoped,
        // same rationale as FilmProductionOrchestrator above.
        services.AddScoped<HumanOS.Services.VideoProductionOrchestrator>();
        services.AddScoped<StructuredLearningAssessmentEngine>();
        services.AddScoped<StructuredLearningRecallEngine>();

        // Hypothesis pre-check answer persistence (2026-08-13) — fixes a
        // real gap: these answers were only ever kept in the browser's
        // localStorage, never reaching the backend. Fully deterministic
        // (no LLM), scoped (takes a DbContext per call).
        services.AddScoped<StructuredLearningHypothesisService>();

        // Real-time Deep Dive (2026-08-10) — same rationale as Recall/
        // Assessment above, ported from Graph's TutorService.SubmitDeepDiveAttemptAsync
        // + DeepDiveLoopGate (reused as-is).
        services.AddSingleton<HumanOS.Agents.Studio.StructuredLearningDeepDiveAgent>();
        services.AddSingleton<HumanOS.Agents.Studio.StructuredLearningVideoPromptAgent>();
        services.AddScoped<StructuredLearningDeepDiveEngine>();

        // "Edit mode" review tools (2026-08-10) — mirrors Graph's
        // BlueprintReviewService/BlueprintStepEditorAgent/ExampleCardEditorAgent.
        services.AddSingleton<HumanOS.Agents.Studio.StructuredLearningStepEditorAgent>();
        services.AddSingleton<HumanOS.Agents.Studio.StructuredLearningExampleCardEditorAgent>();
        services.AddSingleton<HumanOS.Agents.Studio.StructuredLearningApplyYourKnowledgeAgent>();
        services.AddSingleton<HumanOS.Services.WebGroundingSearchService>();
        services.AddScoped<StructuredLearningReviewService>();

        // Professor Lecture Agent (2026-09-06) — generates a personalized, spoken-word
        // masterclass lecture delivered by a professor directly to the student for an Engram.
        services.AddSingleton<HumanOS.Agents.Studio.StructuredLearningProfessorLectureAgent>();
        // Lesson Narration Sync Agent (2026-11-11) — patches ONLY the scene-descriptive
        // sentences of the Teaching narration after its illustration is regenerated, so
        // text/audio and image stay in sync without ever touching pedagogical content.
        services.AddSingleton<HumanOS.Agents.Studio.StructuredLearningLessonNarrationSyncAgent>();
        // Attached Image Explanation Agent (2026-11-12) — vision agent that writes a
        // detailed didactic explanation of a reviewer-attached image, appended to the
        // Teaching step's narration (text + re-synthesized audio).
        services.AddSingleton<HumanOS.Agents.Studio.AttachedImageExplanationAgent>();
        // Image Explanation Enrichment Agent (2026-11-12) — second, text-only pass that
        // weaves live web research findings (via WebGroundingSearchService) into the attached
        // image's explanation, so it enriches rather than just restates what's visible.
        services.AddSingleton<HumanOS.Agents.Studio.ImageExplanationEnrichmentAgent>();
        services.AddScoped<StructuredLearningProfessorLectureService>();
        // Entity Definition Agent (2026-11-28) — backs the student-facing "¿Qué estás
        // aprendiendo?" Learn/Real glossary: writes one standalone, general-purpose
        // definition per Knowledge Graph entity, cached on the entity's own tenant-wide
        // Description field (see GetOrGenerateStructuredLearningEntityDefinitionFunction).
        services.AddSingleton<HumanOS.Agents.Studio.StructuredLearningEntityDefinitionAgent>();

        // Video Frame Narration Agent (2026-11-05) — EXCLUSIVE to video-sourced Structured
        // Learning Engrams (see VideoStructuredLearningPedagogyOrchestrator). Explicitly aligns
        // the already-approved lecture script to each real video frame image, in order, instead
        // of a positional/arithmetic split. Never used by the traditional PDF pipeline.
        services.AddSingleton<HumanOS.Agents.Studio.VideoFrameNarrationAgent>();

        // Engram Card Agent (2026-10-08) — YoungLearner-only "Aprende" sequential card
        // experience (one atomic concept per card, e.g. "Perro"/"Gato"), derived from the
        // section's already-approved Entities/Knowledge Facts. No-ops entirely for
        // "Standard" (enterprise) documents — see StructuredLearningEngramCardService's
        // own PedagogicalAudience gate.
        services.AddSingleton<HumanOS.Agents.Studio.StructuredLearningEngramCardGenerationAgent>();
        services.AddScoped<StructuredLearningEngramCardService>();

        // Grouping game reaction agent (2026-10-08) — stateless, DB-free "step 1"
        // (text+TTS) spoken reaction per tap in the Engram Card Grouping recognition
        // game. Correctness is always judged client-side/deterministically; this
        // agent only phrases Profe's warm reaction naturally.
        services.AddSingleton<HumanOS.Agents.Studio.StructuredLearningEngramCardGameReactionAgent>();

        // Workplace Application Agent (2026-09-06) — generates a personalized real-world
        // workplace case and pre-recorded neural audio tailored to the student's role and SMART objectives.
        services.AddSingleton<HumanOS.Agents.Studio.StructuredLearningWorkplaceApplicationAgent>();
        // CQI-aware variant (2026-09-21) — used for business/employee tenants (not students);
        // lets the employee's CQI Workspace profile subtly influence tone/reflection/growth text.
        services.AddSingleton<HumanOS.Agents.Studio.StructuredLearningWorkplaceMentorAgent>();
        services.AddScoped<HumanOS.Services.StructuredLearningWorkplaceApplicationService>();

        // "Start My Workplace Application" — practice with AI feedback (2026-11-23). Reuses the
        // already-generated Workplace Scenario above; never regenerates it. See
        // HumanOS.Services.StructuredLearningWorkplacePracticeService remarks.
        services.AddSingleton<HumanOS.Agents.Studio.StructuredLearningWorkplacePracticeDesignerAgent>();
        services.AddSingleton<HumanOS.Agents.Studio.StructuredLearningWorkplacePracticeFeedbackAgent>();
        services.AddSingleton<HumanOS.Agents.Studio.StructuredLearningWorkplacePracticeImproveAgent>();
        services.AddScoped<HumanOS.Services.StructuredLearningWorkplacePracticeService>();

        // Traditional course edit tools (2026-08-12) — same review pattern as
        // the structured-learning tools: AI rewrite and direct manual save for
        // chapter titles, lesson titles, and lesson card text.
        services.AddSingleton<HumanOS.Agents.Studio.TraditionalCourseReviewAgent>();
        services.AddScoped<TraditionalCourseReviewService>();
        services.AddSingleton<TraditionalCourseDeletionService>();

        // "Edit mode" add-section feature (2026-08-11) — mirrors Graph's
        // GraphNodeAdditionAgent/AddCapabilityGraphNodeFunction. Singleton
        // (uses IDbContextFactory internally, same as StructuredLearningPedagogyService
        // above, whose own RunAsync it reuses as-is to generate the new
        // section's steps).
        services.AddSingleton<HumanOS.Agents.Studio.StructuredLearningSectionAdditionAgent>();
        services.AddSingleton<StructuredLearningSectionAdditionService>();

        // "Add AI module" feature (2026-11-12) — appends a brand-new
        // AI-generated chapter (one or more Engrams) to an already-existing
        // document, reusing StructuredLearningSectionAdditionService above
        // per Engram. Same non-blocking start/poll pattern as
        // StructuredLearningPedagogyOrchestrator.
        services.AddSingleton<StructuredLearningModuleAdditionOrchestrator>();

        // "Edit mode" delete-section feature (2026-08-11) — mirrors Graph's
        // CapabilityGraphPersistenceService.DeleteNodeAsync. Singleton (uses
        // IDbContextFactory internally, same as the addition service above).
        services.AddSingleton<StructuredLearningSectionDeletionService>();

        // "Edit mode" delete-document feature (2026-08-11) — permanently
        // removes a structured-learning document and all of its generated
        // content. Singleton (uses IDbContextFactory internally to handle
        // the cross-table cascade cleanup atomically).
        services.AddSingleton<StructuredLearningDocumentDeletionService>();

        // On-demand "Profundizar" (Knowledge Expansion) feature (2026-07-20,
        // see /memories/repo/... knowledge-expansion notes): learner-triggered
        // deeper explanation combining the LLM's own knowledge with a live
        // Bing Grounding search, plus an optional diagram. Singleton, same
        // rationale as the other Studio/pipeline services (no per-request
        // state; reuses the already-singleton WebGroundingService/
        // GraphIllustrationImageService).
        services.AddSingleton<HumanOS.Agents.Runtime.KnowledgeExpansionAgent>();
        services.AddSingleton<KnowledgeExpansionService>();

        // Interactive Learning Runtime — Tutor Agent (Paso 4, 2026-07-14,
        // see /memories/repo/human-os-runtime-design.md). Singleton, same
        // pattern as the Studio pipeline agents (no per-request state).
        services.AddSingleton<HumanOS.Agents.Runtime.TutorAgent>();

        // Instructor Runtime — Assessment Evaluator (Runtime Paso 3,
        // 2026-07-17, see /memories/repo/runtime-v1-learning-session-model.md).
        // Singleton, same pattern as the Studio pipeline agents (no
        // per-request state).
        services.AddSingleton<HumanOS.Agents.Runtime.AssessmentEvaluatorAgent>();

        // Instructor Runtime — Adaptive Assessment Agent (2026-07-18): the
        // new dynamic, one-question-at-a-time Assessment redesign. Simple
        // ChatClientAgent pattern (user-confirmed choice, NOT the native
        // Agent Framework Workflow mandate) — coexists with, and does NOT
        // replace, AssessmentEvaluatorAgent above (that one stays wired to
        // the OLD single-free-text evaluate endpoint, grandfathered).
        // Singleton, same pattern as every other agent (no per-request state).
        services.AddSingleton<HumanOS.Agents.Runtime.AdaptiveAssessmentAgent>();

        // Instructor Runtime — Production Evaluator Agent (2026-07-18):
        // formative (non-scoring) grading for the "Aplícalo" (Production)
        // step — see ProductionEvaluationService.cs/ProductionEvaluationGate.
        // Same simple ChatClientAgent pattern. Singleton, same pattern as
        // every other agent (no per-request state).
        services.AddSingleton<HumanOS.Agents.Runtime.ProductionEvaluatorAgent>();

        // TutorAgent V2 — the first agent built under the frozen "Version 2"
        // Agent Framework Workflow mandate (see
        // /memories/repo/agent-framework-native-architecture-mandate.md).
        // Distinct from the OLD HumanOS.Agents.Runtime.TutorAgent above
        // (Runtime #1, still live) — do NOT touch that registration.
        // Singleton, same pattern as every other agent (no per-request
        // state); TutorService (scoped, above) builds a fresh Workflow via
        // TutorWorkflowFactory per call.
        services.AddSingleton<HumanOS.Agents.Runtime.TutorAgentV2>();

        // Real neural Text-to-Speech via Azure AI Speech (fixed
        // 2026-07-16 — explicit user requirement: direct call to the
        // Azure Speech service's neural voices, no LLM/chatbot involved).
        // Singleton: holds no per-request state, same rationale as
        // TutorAgent above.
        services.AddSingleton<AzureSpeechService>();

        // Real, non-human sound-effect generation via ElevenLabs (2026-10-08) —
        // separate from AzureSpeechService above (speech only). Singleton: holds
        // no per-request state.
        services.AddSingleton<ElevenLabsSoundEffectService>();

        // Voice Tutor — ephemeral Azure OpenAI Realtime (gpt-realtime-mini
        // or similar) session minting (2026-07-21, see
        // /memories/repo/human-os-runtime-design.md for the surrounding
        // design discussion). Singleton: holds no per-request state, only
        // wraps IConfiguration + IHttpClientFactory (registered below).
        services.AddSingleton<RealtimeVoiceSessionService>();
        services.AddSingleton<RealtimeVoiceUsageObserverService>();

        // Interactive Learning Runtime — Workflow checkpointing (Paso 3,
        // 2026-07-14, see /memories/repo/human-os-runtime-design.md).
        // SqlRuntimeCheckpointStore is Singleton-safe (only holds
        // IDbContextFactory<HumanOsDbContext>, same pattern as
        // CapabilityCreationOrchestrator). CheckpointManager wraps it with
        // JSON serialization for use by InProcessExecution.RunStreamingAsync/
        // ResumeStreamingAsync when a Runtime session is actually started
        // (a later Paso — not wired to any endpoint yet).
        services.AddSingleton<SqlRuntimeCheckpointStore>();
        services.AddSingleton<ICheckpointStore<JsonElement>>(sp =>
            sp.GetRequiredService<SqlRuntimeCheckpointStore>());
        services.AddSingleton(sp => CheckpointManager.CreateJson(
            sp.GetRequiredService<ICheckpointStore<JsonElement>>(),
            new JsonSerializerOptions()));

        // Add HTTP client factory
        services.AddHttpClient();
    })
    .Build();

// Check if running a test (e.g., `dotnet run -- --run-test`)
if (args.Contains("--run-test"))
{
    using (var scope = host.Services.CreateScope())
    {
        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var test = new HumanOS.Tests.TestCuradorGraphArchitectFlow(config);
        await test.RunAsync();
    }
}
else if (args.Contains("--seed-catalog") || args.Contains("--seed-badges"))
{
    using (var scope = host.Services.CreateScope())
    {
        var dbContext = scope.ServiceProvider.GetRequiredService<HumanOsDbContext>();
        if (args.Contains("--seed-catalog"))
        {
            await HumanOS.Data.CatalogSeeder.SeedGoalsAndMotivationsAsync(dbContext);
        }
        await HumanOS.Data.CatalogSeeder.SeedBadgesAsync(dbContext);
    }
}
else if (args.Contains("--seed-technology-catalog"))
{
    using (var scope = host.Services.CreateScope())
    {
        var dbContextFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<HumanOsDbContext>>();
        await using var dbContext = await dbContextFactory.CreateDbContextAsync();
        await HumanOS.Data.TechnologyCatalogSeeder.SeedAsync(dbContext);
    }
}
else
{
    host.Run();
}
