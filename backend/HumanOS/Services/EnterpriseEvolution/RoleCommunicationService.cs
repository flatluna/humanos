using System.Text.Json;
using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Data;
using HumanOS.EnterpriseEvolution.Communication.Models;
using HumanOS.EnterpriseEvolution.Organization.Models;
using HumanOS.EnterpriseEvolution.Motivation.Models;
using HumanOS.Models.People;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.Services.EnterpriseEvolution;

public sealed class RoleCommunicationService
{
    private readonly HumanOsDbContext _dbContext;
    private readonly RoleCardService _roleCardService;

    public RoleCommunicationService(HumanOsDbContext dbContext, RoleCardService roleCardService)
    {
        _dbContext = dbContext;
        _roleCardService = roleCardService;
    }

    public async Task<PrepareRoleCommunicationsResponse> PrepareAsync(
        Guid initiativeId, Guid actingPersonId, CancellationToken cancellationToken = default)
    {
        var initiative = await _dbContext.TransformationInitiatives
            .AsNoTracking()
            .Where(x => x.InitiativeId == initiativeId && !x.IsDeleted)
            .Select(x => new
            {
                x.InitiativeId, x.TenantId, x.InitiativeName, x.InitiativeNumber,
                StatusName = x.StatusType.Name,
            })
            .SingleAsync(cancellationToken);

        var cards = await _roleCardService.ListByInitiativeAsync(initiativeId, cancellationToken);
        var publishedCards = cards.Where(x => x.Status == RoleCardStatus.Published && x.HasApprovedRoleImpacts).ToList();
        if (publishedCards.Count == 0)
            throw new InvalidOperationException("Publish at least one affected-role Role Card before preparing communications.");
        var questionnaireLanguages = await _dbContext.Set<RoleMotivationQuestionnaire>()
            .AsNoTracking()
            .Where(x => publishedCards.Select(card => card.RoleCardId).Contains(x.RoleCardId)
                && x.Status == RoleMotivationQuestionnaireStatus.Approved)
            .OrderByDescending(x => x.ApprovedAtUtc)
            .Select(x => new { x.RoleCardId, x.RoleCardVersion, x.LanguageCode })
            .ToListAsync(cancellationToken);
        var languageByRoleCard = questionnaireLanguages
            .GroupBy(x => (x.RoleCardId, x.RoleCardVersion))
            .ToDictionary(x => x.Key, x => x.First().LanguageCode);

        var roleIds = publishedCards.Select(x => x.JobRoleId).ToList();
        var affectedPeople = await _dbContext.Set<Person>()
            .AsNoTracking()
            .Where(x => x.TenantId == initiative.TenantId && x.IsActive && x.JobRoleId != null && roleIds.Contains(x.JobRoleId.Value))
            .Select(x => new
            {
                x.PersonId, JobRoleId = x.JobRoleId!.Value, x.ManagerId, x.Email,
                DisplayName = _dbContext.PersonProfiles.Where(p => p.PersonId == x.PersonId).Select(p => p.DisplayName).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var existing = await _dbContext.Set<RoleCommunicationAssignment>()
            .Where(x => x.InitiativeId == initiativeId
                && x.Status != RoleCommunicationStatus.Cancelled
                && x.Status != RoleCommunicationStatus.Superseded)
            .ToListAsync(cancellationToken);
        var created = 0;
        var superseded = 0;
        var now = DateTime.UtcNow;

        foreach (var person in affectedPeople)
        {
            var card = publishedCards.First(x => x.JobRoleId == person.JobRoleId);
            var languageCode = languageByRoleCard.GetValueOrDefault((card.RoleCardId, card.Version));
            var activeForPersonRole = existing
                .Where(x => x.PersonId == person.PersonId && x.RoleId == person.JobRoleId)
                .ToList();
            var existingSameVersion = activeForPersonRole
                .FirstOrDefault(x => x.RoleCardId == card.RoleCardId && x.RoleCardVersion == card.Version);
            if (existingSameVersion is not null)
            {
                if (existingSameVersion.Status == RoleCommunicationStatus.ReadyToSend)
                {
                    var refreshedSnapshot = await BuildSnapshotAsync(
                        initiative.InitiativeName, initiative.InitiativeNumber, card,
                        person.DisplayName, person.ManagerId, languageCode, cancellationToken);
                    existingSameVersion.SnapshotJson = JsonSerializer.Serialize(refreshedSnapshot);
                    var generatedOldMessage = string.IsNullOrWhiteSpace(existingSameVersion.ManagerMessage)
                        || existingSameVersion.ManagerMessage.StartsWith("Tu manager quiere compartir contigo un cambio importante", StringComparison.Ordinal)
                        || existingSameVersion.ManagerMessage.StartsWith("Hola ", StringComparison.OrdinalIgnoreCase)
                        || existingSameVersion.ManagerMessage.StartsWith("Hi ", StringComparison.OrdinalIgnoreCase)
                        || existingSameVersion.ManagerMessage.StartsWith("Your manager wants to share", StringComparison.OrdinalIgnoreCase);
                    if (generatedOldMessage)
                    {
                        existingSameVersion.ManagerMessage = BuildManagerMessage(
                            refreshedSnapshot, person.DisplayName, languageCode);
                    }
                    existingSameVersion.UpdatedAtUtc = now;
                }
                continue;
            }

            foreach (var previous in activeForPersonRole)
            {
                previous.Status = RoleCommunicationStatus.Superseded;
                previous.SupersededAtUtc = now;
                previous.UpdatedAtUtc = now;
                previous.Events.Add(BuildEvent(previous, RoleCommunicationEventType.Superseded, actingPersonId, now,
                    new { newRoleCardVersion = card.Version }));
                superseded++;
            }

            var snapshot = await BuildSnapshotAsync(initiative.InitiativeName, initiative.InitiativeNumber, card, person.DisplayName, person.ManagerId, languageCode, cancellationToken);
            var assignment = new RoleCommunicationAssignment
            {
                CommunicationAssignmentId = Guid.NewGuid(),
                TenantId = initiative.TenantId,
                InitiativeId = initiativeId,
                PersonId = person.PersonId,
                RoleId = person.JobRoleId,
                RoleCardId = card.RoleCardId,
                RoleCardVersion = card.Version,
                ManagerId = person.ManagerId,
                Status = RoleCommunicationStatus.ReadyToSend,
                DeliveryChannel = RoleCommunicationChannel.InApp,
                SnapshotJson = JsonSerializer.Serialize(snapshot),
                ManagerMessage = BuildManagerMessage(snapshot, person.DisplayName, languageCode),
                PreparedAtUtc = now,
                PreparedByPersonId = actingPersonId,
                CommunicationVersion = activeForPersonRole.Count + 1,
                CreatedAtUtc = now,
                UpdatedAtUtc = now,
            };
            assignment.Events.Add(BuildEvent(assignment, RoleCommunicationEventType.Prepared, actingPersonId, now));
            _dbContext.Add(assignment);
            created++;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return new PrepareRoleCommunicationsResponse
        {
            CreatedCount = created,
            SupersededCount = superseded,
            Workspace = await GetWorkspaceAsync(initiativeId, cancellationToken),
        };
    }

    public async Task<RoleCommunicationWorkspaceResponse> GetWorkspaceAsync(
        Guid initiativeId, CancellationToken cancellationToken = default)
    {
        var initiative = await _dbContext.TransformationInitiatives
            .AsNoTracking()
            .Where(x => x.InitiativeId == initiativeId && !x.IsDeleted)
            .Select(x => new { x.InitiativeId, x.InitiativeName, x.InitiativeNumber, Status = x.StatusType.Name })
            .SingleAsync(cancellationToken);
        var assignments = await MapAssignmentsAsync(
            _dbContext.Set<RoleCommunicationAssignment>().AsNoTracking().Where(x => x.InitiativeId == initiativeId),
            cancellationToken);
        var cards = await _roleCardService.ListByInitiativeAsync(initiativeId, cancellationToken);
        var roleIds = cards.Where(x => x.Status == RoleCardStatus.Published && x.HasApprovedRoleImpacts).Select(x => x.JobRoleId).ToList();
        var totalAffected = await _dbContext.Set<Person>()
            .CountAsync(x => x.IsActive && x.JobRoleId != null && roleIds.Contains(x.JobRoleId.Value), cancellationToken);
        var preparedPersonVersions = assignments
            .Where(x => x.Status is not (RoleCommunicationStatus.Cancelled or RoleCommunicationStatus.Superseded))
            .Select(x => x.PersonId).Distinct().Count();
        return new RoleCommunicationWorkspaceResponse
        {
            InitiativeId = initiative.InitiativeId,
            InitiativeName = initiative.InitiativeName,
            InitiativeNumber = initiative.InitiativeNumber,
            InitiativeStatus = initiative.Status,
            TotalAffectedPeople = totalAffected,
            NotPrepared = Math.Max(0, totalAffected - preparedPersonVersions),
            ReadyToSend = assignments.Count(x => x.Status == RoleCommunicationStatus.ReadyToSend),
            Sent = assignments.Count(x => x.Status == RoleCommunicationStatus.Sent),
            Opened = assignments.Count(x => x.Status == RoleCommunicationStatus.Opened),
            Acknowledged = assignments.Count(x => x.Status == RoleCommunicationStatus.Acknowledged),
            ManagerFollowUpRequired = assignments.Count(x => x.Status == RoleCommunicationStatus.ManagerFollowUpRequired),
            FailedDelivery = assignments.Count(x => x.Status == RoleCommunicationStatus.FailedDelivery),
            Assignments = assignments,
        };
    }

    public async Task<RoleCommunicationAssignmentResponse> SendAsync(
        Guid assignmentId, Guid actingPersonId, CancellationToken cancellationToken = default)
    {
        var assignment = await _dbContext.Set<RoleCommunicationAssignment>()
            .Include(x => x.Events)
            .SingleAsync(x => x.CommunicationAssignmentId == assignmentId, cancellationToken);
        if (assignment.Status is RoleCommunicationStatus.Acknowledged or RoleCommunicationStatus.Opened or RoleCommunicationStatus.Sent)
            return (await MapAssignmentsAsync(_dbContext.Set<RoleCommunicationAssignment>().Where(x => x.CommunicationAssignmentId == assignmentId), cancellationToken)).Single();
        if (assignment.Status != RoleCommunicationStatus.ReadyToSend)
            throw new InvalidOperationException("Only Ready to send communications can be sent.");
        var motivationApproved = await _dbContext.Set<RoleMotivationQuestionnaire>()
            .AsNoTracking()
            .AnyAsync(x => x.RoleCardId == assignment.RoleCardId
                && x.RoleCardVersion == assignment.RoleCardVersion
                && x.TemplateVersion == 1
                && x.Status == RoleMotivationQuestionnaireStatus.Approved, cancellationToken);
        if (!motivationApproved)
            throw new InvalidOperationException("Approve the Motivation questionnaire for this Role Card version before sending Communication.");
        assignment.Status = RoleCommunicationStatus.Sent;
        assignment.SentAtUtc = DateTime.UtcNow;
        assignment.SentByPersonId = actingPersonId;
        assignment.UpdatedAtUtc = assignment.SentAtUtc.Value;
        assignment.Events.Add(BuildEvent(assignment, RoleCommunicationEventType.Sent, actingPersonId, assignment.SentAtUtc.Value));
        await _dbContext.SaveChangesAsync(cancellationToken);
        return (await MapAssignmentsAsync(_dbContext.Set<RoleCommunicationAssignment>().Where(x => x.CommunicationAssignmentId == assignmentId), cancellationToken)).Single();
    }

    public async Task<List<RoleCommunicationAssignmentResponse>> GetMineAsync(
        Guid personId, CancellationToken cancellationToken = default)
    {
        return await MapAssignmentsAsync(
            _dbContext.Set<RoleCommunicationAssignment>().AsNoTracking()
                .Where(x => x.PersonId == personId
                    && x.Status != RoleCommunicationStatus.Cancelled
                    && x.Status != RoleCommunicationStatus.Superseded
                    && x.Status != RoleCommunicationStatus.ReadyToSend
                    && x.SentAtUtc != null),
            cancellationToken);
    }

    public async Task<RoleCommunicationAssignmentResponse> OpenAsync(
        Guid assignmentId, Guid personId, string? metadata, CancellationToken cancellationToken = default)
    {
        var assignment = await _dbContext.Set<RoleCommunicationAssignment>().Include(x => x.Events)
            .SingleAsync(x => x.CommunicationAssignmentId == assignmentId && x.PersonId == personId, cancellationToken);
        if (assignment.Status == RoleCommunicationStatus.ReadyToSend)
            throw new InvalidOperationException("This communication has not been sent yet.");
        if (assignment.OpenedAtUtc is null)
        {
            assignment.OpenedAtUtc = DateTime.UtcNow;
            if (assignment.Status == RoleCommunicationStatus.Sent)
                assignment.Status = RoleCommunicationStatus.Opened;
            assignment.UpdatedAtUtc = DateTime.UtcNow;
            assignment.Events.Add(BuildEvent(assignment, RoleCommunicationEventType.Opened, personId, assignment.OpenedAtUtc.Value, metadata));
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        return (await GetMineAsync(personId, cancellationToken)).Single(x => x.CommunicationAssignmentId == assignmentId);
    }

    public async Task<RoleCommunicationAssignmentResponse> AcknowledgeAsync(
        Guid assignmentId, Guid personId, string? auditInfo, CancellationToken cancellationToken = default)
    {
        var assignment = await _dbContext.Set<RoleCommunicationAssignment>().Include(x => x.Events)
            .SingleAsync(x => x.CommunicationAssignmentId == assignmentId && x.PersonId == personId, cancellationToken);
        if (assignment.Status is not (RoleCommunicationStatus.Sent or RoleCommunicationStatus.Opened or RoleCommunicationStatus.ManagerFollowUpRequired))
            return (await GetMineAsync(personId, cancellationToken)).Single(x => x.CommunicationAssignmentId == assignmentId);
        assignment.Status = RoleCommunicationStatus.Acknowledged;
        assignment.AcknowledgedAtUtc = DateTime.UtcNow;
        assignment.AcknowledgedRoleCardVersion = assignment.RoleCardVersion;
        assignment.UpdatedAtUtc = DateTime.UtcNow;
        assignment.Events.Add(BuildEvent(assignment, RoleCommunicationEventType.Acknowledged, personId, assignment.AcknowledgedAtUtc.Value, auditInfo));
        await _dbContext.SaveChangesAsync(cancellationToken);
        return (await GetMineAsync(personId, cancellationToken)).Single(x => x.CommunicationAssignmentId == assignmentId);
    }

    public async Task<CommunicationClarificationResponse> RequestClarificationAsync(
        Guid assignmentId, Guid personId, string? question, CancellationToken cancellationToken = default)
    {
        var assignment = await _dbContext.Set<RoleCommunicationAssignment>().Include(x => x.ClarificationRequests).Include(x => x.Events)
            .SingleAsync(x => x.CommunicationAssignmentId == assignmentId && x.PersonId == personId, cancellationToken);
        if (assignment.ClarificationRequests.Any(x => x.Status == CommunicationClarificationStatus.Open))
            throw new InvalidOperationException("An open clarification request already exists.");
        assignment.Status = RoleCommunicationStatus.ManagerFollowUpRequired;
        assignment.UpdatedAtUtc = DateTime.UtcNow;
        var request = new CommunicationClarificationRequest
        {
            RequestId = Guid.NewGuid(),
            CommunicationAssignmentId = assignmentId,
            PersonId = personId,
            ManagerId = assignment.ManagerId,
            OptionalQuestion = string.IsNullOrWhiteSpace(question) ? null : question.Trim(),
            Status = CommunicationClarificationStatus.Open,
            CreatedAtUtc = DateTime.UtcNow,
        };
        assignment.ClarificationRequests.Add(request);
        assignment.Events.Add(BuildEvent(assignment, RoleCommunicationEventType.ClarificationRequested, personId, DateTime.UtcNow,
            new { request.RequestId }));
        await _dbContext.SaveChangesAsync(cancellationToken);
        return (await MapClarificationAsync(request.RequestId, cancellationToken))!;
    }

    public async Task<CommunicationClarificationResponse> CompleteClarificationAsync(
        Guid requestId, Guid actingPersonId, CancellationToken cancellationToken = default)
    {
        var request = await _dbContext.Set<CommunicationClarificationRequest>()
            .Include(x => x.Assignment).ThenInclude(x => x.Events)
            .SingleAsync(x => x.RequestId == requestId, cancellationToken);
        if (request.ManagerId != actingPersonId)
            throw new InvalidOperationException("Only the employee's manager can complete this clarification.");
        if (request.Status != CommunicationClarificationStatus.Open)
            throw new InvalidOperationException("This clarification is already completed.");
        request.Status = CommunicationClarificationStatus.Completed;
        request.CompletedAtUtc = DateTime.UtcNow;
        request.CompletedByPersonId = actingPersonId;
        request.Assignment.Status = request.Assignment.AcknowledgedAtUtc is null
            ? RoleCommunicationStatus.Opened
            : RoleCommunicationStatus.Acknowledged;
        request.Assignment.UpdatedAtUtc = DateTime.UtcNow;
        request.Assignment.Events.Add(BuildEvent(request.Assignment, RoleCommunicationEventType.ClarificationCompleted, actingPersonId, DateTime.UtcNow));
        await _dbContext.SaveChangesAsync(cancellationToken);
        return (await MapClarificationAsync(requestId, cancellationToken))!;
    }

    public async Task<RoleCommunicationAssignmentResponse> CancelAsync(
        Guid assignmentId, string reason, Guid actingPersonId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reason)) throw new InvalidOperationException("Cancellation reason is required.");
        var assignment = await _dbContext.Set<RoleCommunicationAssignment>().Include(x => x.Events)
            .SingleAsync(x => x.CommunicationAssignmentId == assignmentId, cancellationToken);
        assignment.Status = RoleCommunicationStatus.Cancelled;
        assignment.CancellationReason = reason.Trim();
        assignment.CancelledAtUtc = DateTime.UtcNow;
        assignment.CancelledByPersonId = actingPersonId;
        assignment.UpdatedAtUtc = DateTime.UtcNow;
        assignment.Events.Add(BuildEvent(assignment, RoleCommunicationEventType.Cancelled, actingPersonId, DateTime.UtcNow, new { reason }));
        await _dbContext.SaveChangesAsync(cancellationToken);
        return (await MapAssignmentsAsync(_dbContext.Set<RoleCommunicationAssignment>().Where(x => x.CommunicationAssignmentId == assignmentId), cancellationToken)).Single();
    }

    private async Task<RoleCommunicationSnapshot> BuildSnapshotAsync(
        string initiativeName, string initiativeNumber, RoleCardResponse card, string? personName,
        Guid? managerId, string? languageCode, CancellationToken cancellationToken)
    {
        var managerName = managerId is Guid id
            ? await _dbContext.PersonProfiles.AsNoTracking()
                .Where(x => x.PersonId == id).Select(x => x.DisplayName).FirstOrDefaultAsync(cancellationToken)
            : null;
        var draft = card.AiDraft;
        var course = draft?.LearningUpdates.FirstOrDefault(x => x.StudioDocumentId is not null);
        var primarySource = draft?.LearningUpdates.FirstOrDefault();
        var initiativeId = await _dbContext.RoleCards
            .Where(x => x.RoleCardId == card.RoleCardId)
            .Select(x => x.NarrativeVersion.InitiativeId)
            .SingleAsync(cancellationToken);
        var capabilityChangeTitle = await _dbContext.Set<HumanOS.EnterpriseEvolution.Capabilities.Models.InitiativeCapability>()
            .AsNoTracking()
            .Where(x => x.InitiativeId == initiativeId && x.Engrams.Any(e => course != null && e.Engram.StructuredLearningDocumentId == course.StudioDocumentId))
            .Select(x => x.Name)
            .FirstOrDefaultAsync(cancellationToken);
        var courseMetadata = course?.StudioDocumentId is Guid courseId
            ? await _dbContext.Set<HumanOS.Models.Capabilities.Studio.StructuredLearningDocument>()
                .AsNoTracking()
                .Where(x => x.StructuredLearningDocumentId == courseId)
                .Select(x => new
                {
                    x.ContentUpdatedAtUtc,
                    UpdatedBy = x.CreatedByEmail,
                })
                .SingleOrDefaultAsync(cancellationToken)
            : null;
        var processVersion = primarySource is null
            ? null
            : await _dbContext.ProcessDocuments.AsNoTracking()
                .Where(x => x.StudioDocumentId == primarySource.StudioDocumentId)
                .Select(x => new { x.ProcessDocumentId, x.Version })
                .SingleOrDefaultAsync(cancellationToken);
        return new RoleCommunicationSnapshot
        {
            Title = languageCode?.StartsWith("es", StringComparison.OrdinalIgnoreCase) == true
                ? $"Tu rol en {initiativeName}"
                : $"Your role in {initiativeName}",
            InitiativeName = initiativeName,
            InitiativeNumber = initiativeNumber,
            RoleName = card.JobRoleTitle ?? "Role",
            SourceType = primarySource?.SourceType,
            SourceName = primarySource?.SourceName,
            SourceId = processVersion?.ProcessDocumentId,
            MilestoneName = primarySource?.MilestoneName,
            StudioDocumentId = course?.StudioDocumentId,
            CourseVersion = processVersion?.Version,
            CourseLastUpdatedBy = courseMetadata?.UpdatedBy,
            CourseLastUpdatedAtUtc = courseMetadata?.ContentUpdatedAtUtc,
            CapabilityChangeTitle = capabilityChangeTitle ?? course?.SourceName ?? card.JobRoleTitle,
            ScopeSummary = card.RoleChangeSummary,
            WhatIsChanging = draft?.ChangeSummary ?? card.RoleChangeSummary ?? string.Empty,
            WhatIsNotChanging = await _dbContext.ChangeNarrativeVersions.AsNoTracking()
                .Where(x => x.ChangeNarrativeVersionId == card.NarrativeVersionId)
                .Select(x => x.NotChangingStatement)
                .SingleOrDefaultAsync(cancellationToken),
            NewEngramCount = draft?.NewLearningCount ?? 0,
            ModifiedEngramCount = draft?.ModifiedLearningCount ?? 0,
            LessonsImpacted = draft?.LearningUpdates.Count ?? 0,
            NewEngramTitles = draft?.LearningUpdates.Where(x => x.Action == "New").Select(x => x.Title).ToList() ?? [],
            ModifiedEngramTitles = draft?.LearningUpdates.Where(x => x.Action == "Modified").Select(x => x.Title).ToList() ?? [],
            PublishedCourseUrl = course?.StudioDocumentId is Guid documentId
                ? $"/structured-learning/{documentId}"
                : null,
            ManagerName = managerName,
            EffectiveTiming = null,
        };
    }

    private static RoleCommunicationEvent BuildEvent(
        RoleCommunicationAssignment assignment, string eventType, Guid? actorId, DateTime eventAt, object? metadata = null) =>
        new()
        {
            EventId = Guid.NewGuid(),
            Assignment = assignment,
            EventType = eventType,
            EventAtUtc = eventAt,
            ActorId = actorId,
            Metadata = metadata is null ? null : JsonSerializer.Serialize(metadata),
        };

    private async Task<List<RoleCommunicationAssignmentResponse>> MapAssignmentsAsync(
        IQueryable<RoleCommunicationAssignment> query, CancellationToken cancellationToken)
    {
        var rows = await query.OrderBy(x => x.PreparedAtUtc).ToListAsync(cancellationToken);
        var ids = rows.Select(x => x.PersonId)
            .Concat(rows.Select(x => x.ManagerId).Where(x => x.HasValue).Select(x => x!.Value))
            .Distinct().ToList();
        var names = await _dbContext.PersonProfiles.AsNoTracking()
            .Where(x => ids.Contains(x.PersonId) && x.DisplayName != null)
            .ToDictionaryAsync(x => x.PersonId, x => x.DisplayName!, cancellationToken);
        var emails = await _dbContext.People.AsNoTracking().Where(x => ids.Contains(x.PersonId))
            .ToDictionaryAsync(x => x.PersonId, x => x.Email ?? x.PersonId.ToString(), cancellationToken);
        var roleNames = await _dbContext.JobRoles.AsNoTracking()
            .Where(x => rows.Select(r => r.RoleId).Contains(x.JobRoleId))
            .ToDictionaryAsync(x => x.JobRoleId, x => x.Title, cancellationToken);
        var requestIds = rows.SelectMany(x => x.ClarificationRequests).Select(x => x.RequestId).ToList();
        var events = await _dbContext.Set<RoleCommunicationEvent>().AsNoTracking()
            .Where(x => rows.Select(r => r.CommunicationAssignmentId).Contains(x.CommunicationAssignmentId))
            .OrderBy(x => x.EventAtUtc).ToListAsync(cancellationToken);
        var clarifications = await _dbContext.Set<CommunicationClarificationRequest>().AsNoTracking()
            .Where(x => rows.Select(r => r.CommunicationAssignmentId).Contains(x.CommunicationAssignmentId))
            .ToListAsync(cancellationToken);
        var approvedQuestionnaires = await _dbContext.Set<RoleMotivationQuestionnaire>().AsNoTracking()
            .Where(x => rows.Select(r => r.RoleCardId).Contains(x.RoleCardId)
                && x.Status == RoleMotivationQuestionnaireStatus.Approved)
            .OrderByDescending(x => x.ApprovedAtUtc)
            .ToListAsync(cancellationToken);
        var motivationQuestionnaires = approvedQuestionnaires
            .GroupBy(x => (x.RoleCardId, x.RoleCardVersion))
            .ToDictionary(g => g.Key, g => new
            {
                g.First().QuestionnaireId,
                g.First().LanguageCode,
            });

        return rows.Select(row =>
        {
            var openClarification = clarifications
                .FirstOrDefault(x => x.CommunicationAssignmentId == row.CommunicationAssignmentId
                    && x.Status == CommunicationClarificationStatus.Open);
            return new RoleCommunicationAssignmentResponse
            {
                CommunicationAssignmentId = row.CommunicationAssignmentId,
                InitiativeId = row.InitiativeId,
                PersonId = row.PersonId,
                PersonName = names.GetValueOrDefault(row.PersonId) ?? emails.GetValueOrDefault(row.PersonId) ?? row.PersonId.ToString(),
                RoleId = row.RoleId,
                RoleName = roleNames.GetValueOrDefault(row.RoleId) ?? "Role",
                RoleCardId = row.RoleCardId,
                RoleCardVersion = row.RoleCardVersion,
                ManagerId = row.ManagerId,
                ManagerName = row.ManagerId is Guid id ? names.GetValueOrDefault(id) ?? emails.GetValueOrDefault(id) : null,
                Status = row.Status,
                DeliveryChannel = row.DeliveryChannel,
                PreparedAtUtc = row.PreparedAtUtc,
                SentAtUtc = row.SentAtUtc,
                OpenedAtUtc = row.OpenedAtUtc,
                AcknowledgedAtUtc = row.AcknowledgedAtUtc,
                CommunicationVersion = row.CommunicationVersion,
                MotivationEligible = IsCurrentMotivationEligible(row),
                MotivationQuestionnaireId = motivationQuestionnaires.GetValueOrDefault((row.RoleCardId, row.RoleCardVersion))?.QuestionnaireId,
                LanguageCode = motivationQuestionnaires.GetValueOrDefault((row.RoleCardId, row.RoleCardVersion))?.LanguageCode,
                Content = JsonSerializer.Deserialize<RoleCommunicationSnapshot>(row.SnapshotJson) ?? new(),
                ManagerMessage = row.ManagerMessage,
                OpenClarification = openClarification is null ? null : new CommunicationClarificationResponse
                {
                    RequestId = openClarification.RequestId,
                    CommunicationAssignmentId = openClarification.CommunicationAssignmentId,
                    PersonId = openClarification.PersonId,
                    PersonName = names.GetValueOrDefault(openClarification.PersonId) ?? emails.GetValueOrDefault(openClarification.PersonId) ?? openClarification.PersonId.ToString(),
                    ManagerId = openClarification.ManagerId,
                    ManagerName = openClarification.ManagerId is Guid mid ? names.GetValueOrDefault(mid) ?? emails.GetValueOrDefault(mid) : null,
                    OptionalQuestion = openClarification.OptionalQuestion,
                    Status = openClarification.Status,
                    CreatedAtUtc = openClarification.CreatedAtUtc,
                    CompletedAtUtc = openClarification.CompletedAtUtc,
                },
                Events = events.Where(x => x.CommunicationAssignmentId == row.CommunicationAssignmentId)
                    .Select(x => new RoleCommunicationEventResponse
                    {
                        EventId = x.EventId,
                        EventType = x.EventType,
                        EventAtUtc = x.EventAtUtc,
                        ActorName = x.ActorId is Guid actorId ? names.GetValueOrDefault(actorId) ?? emails.GetValueOrDefault(actorId) : null,
                        Metadata = x.Metadata,
                    }).ToList(),
            };
        }).ToList();
    }

    private static bool IsCurrentMotivationEligible(RoleCommunicationAssignment assignment) =>
        assignment.Status == RoleCommunicationStatus.Acknowledged
        && assignment.AcknowledgedAtUtc != null
        && assignment.AcknowledgedRoleCardVersion == assignment.RoleCardVersion;

    public async Task<RoleCommunicationAssignmentResponse> UpdateManagerMessageAsync(
        Guid assignmentId, string managerMessage, Guid actingPersonId, CancellationToken cancellationToken = default)
    {
        var assignment = await _dbContext.Set<RoleCommunicationAssignment>()
            .Include(x => x.Events)
            .SingleAsync(x => x.CommunicationAssignmentId == assignmentId, cancellationToken);
        if (assignment.Status != RoleCommunicationStatus.ReadyToSend)
            throw new InvalidOperationException("The manager message can only be edited before the communication is sent.");
        if (string.IsNullOrWhiteSpace(managerMessage))
            throw new InvalidOperationException("Manager message is required.");
        assignment.ManagerMessage = managerMessage.Trim();
        assignment.UpdatedAtUtc = DateTime.UtcNow;
        assignment.Events.Add(BuildEvent(assignment, "ManagerMessageUpdated", actingPersonId, assignment.UpdatedAtUtc));
        await _dbContext.SaveChangesAsync(cancellationToken);
        return (await MapAssignmentsAsync(_dbContext.Set<RoleCommunicationAssignment>()
            .Where(x => x.CommunicationAssignmentId == assignmentId), cancellationToken)).Single();
    }

    private static string BuildManagerMessage(RoleCommunicationSnapshot snapshot, string? personName, string? languageCode)
    {
        if (languageCode?.StartsWith("es", StringComparison.OrdinalIgnoreCase) == true)
        {
            var spanishRecipient = string.IsNullOrWhiteSpace(personName) ? "integrante del equipo" : personName;
            var spanishProcessName = string.IsNullOrWhiteSpace(snapshot.SourceName)
                ? snapshot.InitiativeName
                : snapshot.SourceName;
            return $"Hola {spanishRecipient},\n\n" +
                   $"Quería informarte que {spanishProcessName} está evolucionando y necesitamos tu apoyo para que la transición sea exitosa.\n\n" +
                   "Por qué es importante este cambio\n\n" +
                   "Un proceso más consistente nos ayuda a trabajar con expectativas más claras, reducir retrabajo y demostrar preparación antes de avanzar de forma independiente al trabajo con clientes. " +
                   "Esto fortalece la ejecución del equipo y de la compañía.\n\n" +
                   $"Qué cambia en tu rol de {snapshot.RoleName}\n\n" +
                   $"{snapshot.WhatIsChanging}\n\n" +
                   "Tu actualización de aprendizaje\n\n" +
                   $"Hay {snapshot.NewEngramCount} Engrams nuevos por aprender y {snapshot.ModifiedEngramCount} Engrams actualizados por repasar. " +
                   "El Role Card aprobado a continuación contiene el impacto exacto en el aprendizaje y el enlace al curso publicado.\n\n" +
                   "Cómo te apoyaremos\n\n" +
                   "Tu manager y el equipo de implementación te ayudarán a resolver preguntas, aclarar prioridades y eliminar bloqueos durante la transición.\n\n" +
                   "Revisa el Role Card y confirma que lo recibiste. Si algo no queda claro, puedes solicitar seguimiento antes de continuar.\n\n" +
                   "Gracias,\n" +
                   $"{snapshot.ManagerName ?? "Tu manager"}";
        }

        var recipient = string.IsNullOrWhiteSpace(personName) ? "team member" : personName;
        var processName = string.IsNullOrWhiteSpace(snapshot.SourceName)
            ? snapshot.InitiativeName
            : snapshot.SourceName;
        return $"Hi {recipient},\n\n" +
               $"I hope this message finds you well. I wanted to let you know that {processName} is evolving, and we need your support to make the transition successful.\n\n" +
               "Why this change is important\n\n" +
               "A more consistent process helps us work with clearer expectations, reduce rework, and demonstrate readiness before moving independently into customer work. " +
               "This supports stronger execution for the team and the company.\n\n" +
               $"What changes for your {snapshot.RoleName} role\n\n" +
               $"{snapshot.WhatIsChanging}\n\n" +
               "Your learning update\n\n" +
               $"There are {snapshot.NewEngramCount} new Engrams to learn and {snapshot.ModifiedEngramCount} updated Engrams to review. " +
               "The approved Role Card below contains the exact learning impact and the link to the published course.\n\n" +
               "How we will support you\n\n" +
               "Your manager and the implementation team will help answer questions, clarify priorities, and remove blockers during the transition.\n\n" +
               "Please review the Role Card and acknowledge that you received it. If anything is unclear, you can request a follow-up before continuing.\n\n" +
               "Thank you,\n" +
               $"{snapshot.ManagerName ?? "Your manager"}";
    }

    private async Task<CommunicationClarificationResponse?> MapClarificationAsync(
        Guid requestId, CancellationToken cancellationToken)
    {
        var rows = await _dbContext.Set<CommunicationClarificationRequest>().AsNoTracking()
            .Where(x => x.RequestId == requestId).ToListAsync(cancellationToken);
        if (rows.Count == 0) return null;
        var personIds = rows.Select(x => x.PersonId).Concat(rows.Where(x => x.ManagerId.HasValue).Select(x => x.ManagerId!.Value)).Distinct().ToList();
        var names = await _dbContext.PersonProfiles.AsNoTracking().Where(x => personIds.Contains(x.PersonId))
            .ToDictionaryAsync(x => x.PersonId, x => x.DisplayName ?? x.PersonId.ToString(), cancellationToken);
        var row = rows[0];
        return new CommunicationClarificationResponse
        {
            RequestId = row.RequestId,
            CommunicationAssignmentId = row.CommunicationAssignmentId,
            PersonId = row.PersonId,
            PersonName = names.GetValueOrDefault(row.PersonId) ?? row.PersonId.ToString(),
            ManagerId = row.ManagerId,
            ManagerName = row.ManagerId is Guid id ? names.GetValueOrDefault(id) : null,
            OptionalQuestion = row.OptionalQuestion,
            Status = row.Status,
            CreatedAtUtc = row.CreatedAtUtc,
            CompletedAtUtc = row.CompletedAtUtc,
        };
    }
}
