using HumanOS.Data;
using HumanOS.Storage;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.Services;

/// <summary>Per-table/category row counts (and blob counts) actually
/// removed by <see cref="TenantDeletionService.DeleteTenantAsync"/> — shown
/// to the reviewer as the "mega warning" deletion receipt. Global/shared
/// catalog content (Capability, CapabilityGraph, Programs) is never touched.
/// Structured Learning courses and Engrams owned by the tenant are deleted,
/// including their generated media, runtime usage, and enrollment links.</summary>
public sealed class TenantDeletionSummary
{
    public Guid TenantId { get; set; }

    public string TenantName { get; set; } = string.Empty;

    public Dictionary<string, int> DeletedRowsByTable { get; } = new();

    public int DeletedBlobCount { get; set; }

    public int TotalRowsDeleted => DeletedRowsByTable.Values.Sum();
}

/// <summary>Irreversibly deletes a Tenant and everything exclusively owned
/// by it (2026-10-01) — its people and every one of their records, its org
/// catalog (Departments/JobRoles/Skills/Certifications/Responsibilities/
/// Tools/Activities/ExperienceRequirements), its Film/Video Productions,
/// its invitations, logo, and every Structured Learning course/Engram owned
/// by the tenant. Shared Capability, CapabilityGraph and Program catalogs
/// are not deleted.</summary>
public sealed class TenantDeletionService
{
    private readonly IDbContextFactory<HumanOsDbContext> _dbContextFactory;
    private readonly TenantLogoStorageService _logoStorage;
    private readonly PersonProfilePhotoStorageService _photoStorage;
    private readonly SkillDocumentStorageService _skillDocumentStorage;
    private readonly CapabilityGraphIllustrationStorageService _illustrationStorage;
    private readonly CapabilityMaterialStorageService _materialStorage;
    private readonly VideoProductionOrchestrator _videoProductionOrchestrator;

    public TenantDeletionService(
        IDbContextFactory<HumanOsDbContext> dbContextFactory,
        TenantLogoStorageService logoStorage,
        PersonProfilePhotoStorageService photoStorage,
        SkillDocumentStorageService skillDocumentStorage,
        CapabilityGraphIllustrationStorageService illustrationStorage,
        CapabilityMaterialStorageService materialStorage,
        VideoProductionOrchestrator videoProductionOrchestrator)
    {
        _dbContextFactory = dbContextFactory;
        _logoStorage = logoStorage;
        _photoStorage = photoStorage;
        _skillDocumentStorage = skillDocumentStorage;
        _illustrationStorage = illustrationStorage;
        _materialStorage = materialStorage;
        _videoProductionOrchestrator = videoProductionOrchestrator;
    }

    /// <summary>Requires the caller to pass the tenant's own Slug as
    /// <paramref name="confirmationSlug"/> (case-insensitive) — the "mega
    /// warning" gate: the frontend must make the reviewer type the
    /// company's slug/name before this is even called, and the backend
    /// re-checks it so no UI bug can trigger an accidental delete.</summary>
    public async Task<TenantDeletionSummary> DeleteTenantAsync(
        Guid tenantId, string confirmationSlug, CancellationToken cancellationToken)
    {
        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        var tenant = await dbContext.Tenants.FirstOrDefaultAsync(t => t.TenantId == tenantId, cancellationToken)
            ?? throw new InvalidOperationException($"Tenant {tenantId} not found.");

        if (!string.Equals(tenant.Slug, confirmationSlug, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Confirmation text does not match this tenant's slug. Nothing was deleted.");
        }

        var summary = new TenantDeletionSummary { TenantId = tenantId, TenantName = tenant.Name };

        // ---- Blobs first (best-effort, never blocks the SQL delete) ----
        await DeleteBlobsAsync(dbContext, tenant, summary, cancellationToken);

        // ---- SQL rows, deepest children first, inside one transaction ----
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var personIdsSql = "(SELECT PersonId FROM Person WHERE TenantId = {0})";
        var documentIdsSql =
            $"(SELECT StructuredLearningDocumentId FROM StructuredLearningDocument WHERE TenantId = '{tenantId}')";

        async Task ExecAsync(string label, string sql)
        {
            try
            {
                var rows = await dbContext.Database.ExecuteSqlRawAsync(sql, cancellationToken);
                summary.DeletedRowsByTable[label] = rows;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Tenant deletion failed while deleting '{label}': {ex.Message}", ex);
            }
        }

        // Learning runtime (deepest first) — table names here are PLURAL
        // (LearningSessions/LearningSessionNodes/LearningSessionSteps/
        // LearningEvidences/LearningAssessmentResults/AssessmentRounds/
        // AssessmentQuestions), per their EF Core Fluent ToTable() overrides —
        // do NOT "fix" these to singular.
        await ExecAsync("LearningAssessmentResult",
            $"DELETE r FROM LearningAssessmentResults r INNER JOIN LearningSessionNodes n ON r.LearningSessionNodeId = n.LearningSessionNodeId INNER JOIN LearningSessions s ON n.LearningSessionId = s.LearningSessionId WHERE s.PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("AssessmentQuestion",
            $"DELETE q FROM AssessmentQuestions q INNER JOIN AssessmentRounds ar ON q.AssessmentRoundId = ar.AssessmentRoundId INNER JOIN LearningSessionNodes n ON ar.LearningSessionNodeId = n.LearningSessionNodeId INNER JOIN LearningSessions s ON n.LearningSessionId = s.LearningSessionId WHERE s.PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("AssessmentRound",
            $"DELETE ar FROM AssessmentRounds ar INNER JOIN LearningSessionNodes n ON ar.LearningSessionNodeId = n.LearningSessionNodeId INNER JOIN LearningSessions s ON n.LearningSessionId = s.LearningSessionId WHERE s.PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("LearningEvidence",
            $"DELETE e FROM LearningEvidences e INNER JOIN LearningSessionSteps st ON e.LearningSessionStepId = st.LearningSessionStepId INNER JOIN LearningSessionNodes n ON st.LearningSessionNodeId = n.LearningSessionNodeId INNER JOIN LearningSessions s ON n.LearningSessionId = s.LearningSessionId WHERE s.PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("LearningSessionStep",
            $"DELETE st FROM LearningSessionSteps st INNER JOIN LearningSessionNodes n ON st.LearningSessionNodeId = n.LearningSessionNodeId INNER JOIN LearningSessions s ON n.LearningSessionId = s.LearningSessionId WHERE s.PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("LearningSessionNode",
            $"DELETE n FROM LearningSessionNodes n INNER JOIN LearningSessions s ON n.LearningSessionId = s.LearningSessionId WHERE s.PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("LearningSession",
            $"DELETE FROM LearningSessions WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");

        // Structured Learning runtime rows intentionally have no FKs to their
        // documents, sections or sessions, so remove them explicitly before the
        // owned course graph.
        await ExecAsync("StructuredLearningEngramRuntimeUsage",
            $"DELETE FROM StructuredLearningEngramRuntimeUsages WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")} OR StructuredLearningDocumentId IN {documentIdsSql}");
        await ExecAsync("StructuredLearningEngramSessionStep",
            $"DELETE st FROM StructuredLearningEngramSessionSteps st INNER JOIN StructuredLearningEngramSessions s ON st.StructuredLearningEngramSessionId = s.StructuredLearningEngramSessionId WHERE s.PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")} OR s.StructuredLearningDocumentId IN {documentIdsSql}");
        await ExecAsync("StructuredLearningEngramSession",
            $"DELETE FROM StructuredLearningEngramSessions WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")} OR StructuredLearningDocumentId IN {documentIdsSql}");
        await ExecAsync("StructuredLearningGenerationUsage",
            $"DELETE FROM StructuredLearningGenerationUsage WHERE StructuredLearningDocumentId IN {documentIdsSql}");
        await ExecAsync("StructuredLearningDocumentEnrollment (all learners)",
            $"DELETE FROM StructuredLearningDocumentEnrollment WHERE StructuredLearningDocumentId IN {documentIdsSql}");

        // Structured Learning per-student state.
        await ExecAsync("StructuredLearningAssessmentQuestionAttempt",
            $"DELETE a FROM StructuredLearningAssessmentQuestionAttempt a INNER JOIN StructuredLearningAssessmentRound r ON a.StructuredLearningAssessmentRoundId = r.StructuredLearningAssessmentRoundId WHERE r.PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("StructuredLearningAssessmentRound",
            $"DELETE FROM StructuredLearningAssessmentRound WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("StructuredLearningRecallAttempt",
            $"DELETE FROM StructuredLearningRecallAttempt WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("StructuredLearningHypothesisResponse",
            $"DELETE FROM StructuredLearningHypothesisResponse WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("StructuredLearningPersonSectionState",
            $"DELETE FROM StructuredLearningPersonSectionState WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("StructuredLearningDocumentEnrollment",
            $"DELETE FROM StructuredLearningDocumentEnrollment WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");

        // Capability (enrollment/evidence link rows only — never Capability/CapabilityGraph themselves)
        // RecallAttempt/CapabilityPractice/CapabilityEvidence link via PersonCapabilityId, not PersonId directly.
        await ExecAsync("RecallAttempt",
            $"DELETE r FROM RecallAttempt r INNER JOIN PersonCapability pc ON r.PersonCapabilityId = pc.PersonCapabilityId WHERE pc.PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("CapabilityPractice",
            $"DELETE c FROM CapabilityPractice c INNER JOIN PersonCapability pc ON c.PersonCapabilityId = pc.PersonCapabilityId WHERE pc.PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("CapabilityEvidence",
            $"DELETE c FROM CapabilityEvidence c INNER JOIN PersonCapability pc ON c.PersonCapabilityId = pc.PersonCapabilityId WHERE pc.PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("CapabilityEnrollment",
            $"DELETE FROM CapabilityEnrollment WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("PersonCapability",
            $"DELETE FROM PersonCapability WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("ProgramEnrollment",
            $"DELETE FROM ProgramEnrollment WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");

        // Practice / assessments / evidence
        await ExecAsync("PracticeAttempt",
            $"DELETE a FROM PracticeAttempt a INNER JOIN PracticeSession s ON a.PracticeSessionId = s.PracticeSessionId WHERE s.PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("PracticeSession",
            $"DELETE FROM PracticeSession WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("AssessmentAttempt",
            $"DELETE FROM AssessmentAttempt WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("Evidence",
            $"DELETE FROM Evidence WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("EngramReviewCompletion",
            $"DELETE FROM EngramReviewCompletions WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("EngramImpactScore",
            $"DELETE FROM EngramImpactScore WHERE EmployeeId IN {string.Format(personIdsSql, $"'{tenantId}'")}");

        // Goals / projects / motivations
        await ExecAsync("PersonGoal",
            $"DELETE FROM PersonGoal WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("PersonProject",
            $"DELETE FROM PersonProject WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("PersonMotivation",
            $"DELETE FROM PersonMotivation WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");

        // Gamification
        await ExecAsync("PlayerBadge",
            $"DELETE FROM PlayerBadge WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("RewardLedgerEntry",
            $"DELETE FROM RewardLedgerEntry WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("PlayerProfile",
            $"DELETE FROM PlayerProfile WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");

        // Saved searches / growth / agent chat
        await ExecAsync("GrowWithUsSavedSearch",
            $"DELETE FROM GrowWithUsSavedSearch WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("ContentRecommendationSavedSearch",
            $"DELETE FROM ContentRecommendationSavedSearch WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("GrowthAction",
            $"DELETE FROM GrowthAction WHERE TenantId = '{tenantId}' OR PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("AgentMessage",
            $"DELETE FROM AgentMessage WHERE TenantId = '{tenantId}' OR PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("PersonCurrentSituation",
            $"DELETE FROM PersonCurrentSituation WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("PersonFutureDirection",
            $"DELETE FROM PersonFutureDirection WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("PersonStartingPoint",
            $"DELETE FROM PersonStartingPoint WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("HumanState",
            $"DELETE FROM HumanState WHERE TenantId = '{tenantId}' OR PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("HumanProfile",
            $"DELETE FROM HumanProfile WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");

        // Person's own profile/resume/job-description/career records
        await ExecAsync("PersonProfile.CurrentJobDescriptionId (cleared)",
            $"UPDATE PersonProfile SET CurrentJobDescriptionId = NULL WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("JobDescriptionRecord",
            $"DELETE FROM JobDescription WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("PersonCareerPlan",
            $"DELETE FROM PersonCareerPlan WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("PersonAcademicPreferences",
            $"DELETE FROM PersonAcademicPreferences WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("PersonCqiProfile",
            $"DELETE FROM PersonCqiProfile WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("PersonResume",
            $"DELETE FROM PersonResume WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");
        await ExecAsync("PersonProfile",
            $"DELETE FROM PersonProfile WHERE PersonId IN {string.Format(personIdsSql, $"'{tenantId}'")}");

        // Tenant invitations
        await ExecAsync("TenantInvitation", $"DELETE FROM TenantInvitation WHERE TenantId = '{tenantId}'");

        // Film Productions (DB rows only here — blobs already removed above)
        await ExecAsync("FilmScene",
            $"DELETE sc FROM FilmScene sc INNER JOIN FilmProduction p ON sc.FilmProductionId = p.FilmProductionId WHERE p.TenantId = '{tenantId}'");
        await ExecAsync("FilmProduction", $"DELETE FROM FilmProduction WHERE TenantId = '{tenantId}'");
        // Video Productions: rows + blobs already fully removed by
        // VideoProductionOrchestrator.DeleteProductionAsync in DeleteBlobsAsync above.

        // Structured Learning courses/Engrams owned by this tenant. Knowledge
        // graph links with Restrict delete behavior are removed first; deleting
        // each document then cascades to its sections, pedagogy steps,
        // illustrations, assessments, facts and the rest of its Engram graph.
        await ExecAsync("StructuredLearningKnowledgeFactGraphPathStep",
            $"DELETE p FROM KnowledgeFactGraphPathSteps p INNER JOIN StructuredLearningConnection c ON p.ConnectionId = c.StructuredLearningConnectionId WHERE c.TenantId = '{tenantId}'");
        await ExecAsync("StructuredLearningConnection",
            $"DELETE FROM StructuredLearningConnection WHERE TenantId = '{tenantId}'");
        await ExecAsync("StructuredLearningEntitySection",
            $"DELETE FROM StructuredLearningEntitySection WHERE TenantId = '{tenantId}'");
        await ExecAsync("StructuredLearningChapterDesign",
            $"DELETE FROM StructuredLearningChapterDesign WHERE StructuredLearningDocumentId IN {documentIdsSql}");
        await ExecAsync("StructuredLearningDocumentVisibilityAudit",
            $"DELETE FROM StructuredLearningDocumentVisibilityAudit WHERE StructuredLearningDocumentId IN {documentIdsSql}");
        await ExecAsync("StructuredLearningVideoGenerationLog",
            $"DELETE FROM StructuredLearningVideoGenerationLogs WHERE TenantId = '{tenantId}'");
        await ExecAsync("StructuredLearningDocument (courses and Engrams)",
            $"DELETE FROM StructuredLearningDocument WHERE TenantId = '{tenantId}'");

        // Tenant-scoped ontology catalogs that remain after owned documents
        // are gone. Shared Capability/CapabilityGraph/Program catalogs are
        // intentionally outside this deletion scope.
        await ExecAsync("StructuredLearningEntity",
            $"DELETE FROM StructuredLearningEntity WHERE TenantId = '{tenantId}'");
        await ExecAsync("StructuredLearningEntityClass",
            $"DELETE FROM StructuredLearningEntityClass WHERE TenantId = '{tenantId}'");
        await ExecAsync("StructuredLearningRelationshipClass",
            $"DELETE FROM StructuredLearningRelationshipClass WHERE TenantId = '{tenantId}'");
        await ExecAsync("StructuredLearningTopic",
            $"DELETE FROM StructuredLearningTopic WHERE TenantId = '{tenantId}'");

        // Family data has a Restrict FK from FamilyMaster to Tenant. Remove
        // its education rows before members, then the master.
        await ExecAsync("FamilyMemberEducation",
            $"DELETE FROM FamilyMemberEducation WHERE TenantId = '{tenantId}' OR FamilyId IN (SELECT FamilyId FROM FamilyMaster WHERE TenantId = '{tenantId}')");
        await ExecAsync("FamilyMember",
            $"DELETE FROM FamilyMember WHERE FamilyId IN (SELECT FamilyId FROM FamilyMaster WHERE TenantId = '{tenantId}')");
        await ExecAsync("FamilyMaster",
            $"DELETE FROM FamilyMaster WHERE TenantId = '{tenantId}'");

        // People themselves
        await ExecAsync("Person", $"DELETE FROM Person WHERE TenantId = '{tenantId}'");

        // Org catalog join tables, then catalog rows, then JobRole/Department
        await ExecAsync("JobRoleSkill",
            $"DELETE jrs FROM JobRoleSkill jrs INNER JOIN JobRole jr ON jrs.JobRoleId = jr.JobRoleId WHERE jr.TenantId = '{tenantId}'");
        await ExecAsync("JobRoleActivity",
            $"DELETE jra FROM JobRoleActivity jra INNER JOIN JobRole jr ON jra.JobRoleId = jr.JobRoleId WHERE jr.TenantId = '{tenantId}'");
        await ExecAsync("JobRoleResponsibility",
            $"DELETE jrr FROM JobRoleResponsibility jrr INNER JOIN JobRole jr ON jrr.JobRoleId = jr.JobRoleId WHERE jr.TenantId = '{tenantId}'");
        await ExecAsync("JobRoleExperienceRequirement",
            $"DELETE jre FROM JobRoleExperienceRequirement jre INNER JOIN JobRole jr ON jre.JobRoleId = jr.JobRoleId WHERE jr.TenantId = '{tenantId}'");
        await ExecAsync("JobRoleCertification",
            $"DELETE jrc FROM JobRoleCertification jrc INNER JOIN JobRole jr ON jrc.JobRoleId = jr.JobRoleId WHERE jr.TenantId = '{tenantId}'");
        await ExecAsync("JobRoleTool",
            $"DELETE jrt FROM JobRoleTool jrt INNER JOIN JobRole jr ON jrt.JobRoleId = jr.JobRoleId WHERE jr.TenantId = '{tenantId}'");
        await ExecAsync("DepartmentJobRole",
            $"DELETE djr FROM DepartmentJobRole djr INNER JOIN Department d ON djr.DepartmentId = d.DepartmentId WHERE d.TenantId = '{tenantId}'");

        await ExecAsync("Skill", $"DELETE FROM Skill WHERE TenantId = '{tenantId}'");
        await ExecAsync("Certification", $"DELETE FROM Certification WHERE TenantId = '{tenantId}'");
        await ExecAsync("Responsibility", $"DELETE FROM Responsibility WHERE TenantId = '{tenantId}'");
        await ExecAsync("Tool", $"DELETE FROM Tool WHERE TenantId = '{tenantId}'");
        await ExecAsync("Activity", $"DELETE FROM Activity WHERE TenantId = '{tenantId}'");
        await ExecAsync("ExperienceRequirement", $"DELETE FROM ExperienceRequirement WHERE TenantId = '{tenantId}'");

        // JobRole self-reference (ReportsToJobRoleId) must be cleared before deleting the rows
        await ExecAsync("JobRole.ReportsToJobRoleId (cleared)",
            $"UPDATE JobRole SET ReportsToJobRoleId = NULL WHERE TenantId = '{tenantId}'");
        await ExecAsync("JobRole", $"DELETE FROM JobRole WHERE TenantId = '{tenantId}'");

        // Department self-reference (ParentDepartmentId) must be cleared before deleting the rows
        await ExecAsync("Department.ParentDepartmentId (cleared)",
            $"UPDATE Department SET ParentDepartmentId = NULL WHERE TenantId = '{tenantId}'");
        await ExecAsync("Department", $"DELETE FROM Department WHERE TenantId = '{tenantId}'");

        // Finally, the tenant itself
        await ExecAsync("Tenant", $"DELETE FROM Tenant WHERE TenantId = '{tenantId}'");

        await transaction.CommitAsync(cancellationToken);

        return summary;
    }

    private async Task DeleteBlobsAsync(
        HumanOsDbContext dbContext, Models.Tenancy.Tenant tenant, TenantDeletionSummary summary, CancellationToken cancellationToken)
    {
        var tenantId = tenant.TenantId;

        try
        {
            if (await _materialStorage.DeleteTenantContainerAsync(tenantId, cancellationToken))
            {
                summary.DeletedBlobCount++;
            }
        }
        catch (Exception) when (true) { /* best-effort, never blocks */ }

        try
        {
            if (await _logoStorage.DeleteLogoAsync(tenantId, cancellationToken))
            {
                summary.DeletedBlobCount++;
            }
        }
        catch (Exception) when (true) { /* best-effort, never blocks */ }

        try
        {
            var skillDocPaths = await dbContext.Skills
                .Where(s => s.TenantId == tenantId && s.DocumentStoragePath != null)
                .Select(s => s.DocumentStoragePath!)
                .ToListAsync(cancellationToken);
            foreach (var path in skillDocPaths)
            {
                await _skillDocumentStorage.DeleteSkillDocumentAsync(tenantId, path, cancellationToken);
                summary.DeletedBlobCount++;
            }
        }
        catch (Exception) when (true) { /* best-effort */ }

        try
        {
            var documentIds = await dbContext.StructuredLearningDocuments
                .Where(d => d.TenantId == tenantId)
                .Select(d => d.StructuredLearningDocumentId)
                .ToListAsync(cancellationToken);

            var sectionIds = await dbContext.StructuredLearningDocumentSections
                .Where(s => documentIds.Contains(s.StructuredLearningDocumentId))
                .Select(s => s.StructuredLearningDocumentSectionId)
                .ToListAsync(cancellationToken);

            var paths = new List<string>();
            paths.AddRange(await dbContext.StructuredLearningDocuments
                .Where(d => documentIds.Contains(d.StructuredLearningDocumentId) && d.BrandLogoStoragePath != null)
                .Select(d => d.BrandLogoStoragePath!)
                .ToListAsync(cancellationToken));
            paths.AddRange(await dbContext.StructuredLearningChapterDesigns
                .Where(d => documentIds.Contains(d.StructuredLearningDocumentId) && d.BrandLogoStoragePath != null)
                .Select(d => d.BrandLogoStoragePath!)
                .ToListAsync(cancellationToken));
            paths.AddRange(await dbContext.StructuredLearningIllustrations
                .Where(i => sectionIds.Contains(i.StructuredLearningDocumentSectionId))
                .Select(i => i.StoragePath)
                .ToListAsync(cancellationToken));
            paths.AddRange(await dbContext.StructuredLearningIllustrations
                .Where(i => sectionIds.Contains(i.StructuredLearningDocumentSectionId) && i.AiExplanationAudioStoragePath != null)
                .Select(i => i.AiExplanationAudioStoragePath!)
                .ToListAsync(cancellationToken));

            foreach (var path in paths.Where(path => !string.IsNullOrWhiteSpace(path)).Distinct())
            {
                await _illustrationStorage.DeleteIllustrationAsync(path, cancellationToken);
                summary.DeletedBlobCount++;
            }
        }
        catch (Exception) when (true) { /* best-effort */ }

        var personIds = await dbContext.People
            .Where(p => p.TenantId == tenantId)
            .Select(p => p.PersonId)
            .ToListAsync(cancellationToken);

        foreach (var personId in personIds)
        {
            try
            {
                summary.DeletedBlobCount += await _photoStorage.DeletePhotosAsync(tenantId, personId, cancellationToken);
            }
            catch (Exception) when (true) { /* best-effort */ }
        }

        var filmProductionIds = await dbContext.FilmProductions
            .Where(p => p.TenantId == tenantId)
            .Select(p => p.FilmProductionId)
            .ToListAsync(cancellationToken);

        foreach (var filmProductionId in filmProductionIds)
        {
            var scenes = await dbContext.FilmScenes
                .Where(s => s.FilmProductionId == filmProductionId)
                .ToListAsync(cancellationToken);
            foreach (var scene in scenes)
            {
                foreach (var path in new[] { scene.AnchorImageStoragePath, scene.FinalImageStoragePath, scene.FinalVideoStoragePath })
                {
                    if (string.IsNullOrWhiteSpace(path)) continue;
                    try { await _illustrationStorage.DeleteIllustrationAsync(path, cancellationToken); summary.DeletedBlobCount++; }
                    catch (Exception) when (true) { /* best-effort */ }
                }
            }
        }

        var videoProductionIds = await dbContext.VideoProductions
            .Where(p => p.TenantId == tenantId)
            .Select(p => p.VideoProductionId)
            .ToListAsync(cancellationToken);

        foreach (var videoProductionId in videoProductionIds)
        {
            try
            {
                await _videoProductionOrchestrator.DeleteProductionAsync(videoProductionId, cancellationToken);
                summary.DeletedBlobCount++;
            }
            catch (Exception) when (true) { /* best-effort — row deletion below is the source of truth */ }
        }
    }
}
