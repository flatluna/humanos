using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Data;
using HumanOS.EnterpriseEvolution.Audit.Models;
using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using HumanOS.EnterpriseEvolution.Transformation.Models;
using HumanOS.Models.People;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.Services.EnterpriseEvolution;

public sealed class ChangeDecisionReviewService
{
    private const string Ready = "READY_FOR_DECISION";
    private const string ReadyWithConditions = "READY_WITH_CONDITIONS";
    private const string NotReady = "NOT_READY_FOR_DECISION";

    private readonly HumanOsDbContext _dbContext;

    public ChangeDecisionReviewService(HumanOsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<ReviewDecisionSummary> GetReviewAsync(Guid initiativeId, CancellationToken cancellationToken = default)
    {
        var initiative = await _dbContext.Set<TransformationInitiative>()
            .AsNoTracking()
            .Include(x => x.SponsorPerson)
            .SingleOrDefaultAsync(x => x.InitiativeId == initiativeId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"Initiative {initiativeId} was not found.");

        var reviewedVersionId = initiative.CurrentDraftNarrativeVersionId ?? initiative.CurrentApprovedNarrativeVersionId;
        var version = reviewedVersionId is Guid versionId
            ? await _dbContext.Set<ChangeNarrativeVersion>()
                .AsNoTracking()
                .SingleOrDefaultAsync(x => x.ChangeNarrativeVersionId == versionId && !x.IsDeleted, cancellationToken)
            : await _dbContext.Set<ChangeNarrativeVersion>()
                .AsNoTracking()
                .Where(x => x.InitiativeId == initiative.InitiativeId && !x.IsDeleted)
                .OrderByDescending(x => x.VersionNumber)
                .FirstOrDefaultAsync(cancellationToken);

        var summary = await BuildSummaryAsync(initiative, version, cancellationToken);
        var decisions = version is null
            ? []
            : await _dbContext.Set<ChangeDecision>()
                .AsNoTracking()
                .Where(x => x.NarrativeVersionId == version.ChangeNarrativeVersionId && !x.IsDeleted)
                .OrderByDescending(x => x.DecisionAtUtc)
                .Include(x => x.DecisionType)
                .Include(x => x.DecisionMakerPerson)
                .Include(x => x.Items)
                .ToListAsync(cancellationToken);

        var personIds = decisions
            .SelectMany(x => x.Items)
            .Where(x => x.AssignedOwnerPersonId.HasValue)
            .Select(x => x.AssignedOwnerPersonId!.Value)
            .Concat(decisions.Where(x => x.DecisionMakerPersonId.HasValue).Select(x => x.DecisionMakerPersonId!.Value))
            .Distinct()
            .ToList();
        var names = await ResolveNamesAsync(personIds, cancellationToken);
        summary.Decisions = decisions.Where(x => !x.IsDraft).Select(x => ToResponse(x, version!.VersionNumber, names)).ToList();
        summary.Draft = decisions.Where(x => x.IsDraft).Select(x => ToResponse(x, version!.VersionNumber, names)).FirstOrDefault();
        var latestRecorded = decisions.FirstOrDefault(x => !x.IsDraft);
        summary.ApprovedVersionChanged =
            (initiative.CurrentDraftNarrativeVersionId.HasValue &&
             initiative.CurrentApprovedNarrativeVersionId.HasValue &&
             initiative.CurrentDraftNarrativeVersionId != initiative.CurrentApprovedNarrativeVersionId) ||
            (latestRecorded is not null &&
             await HasMaterialChangesSinceAsync(initiative, version, latestRecorded.DecisionAtUtc, cancellationToken));

        return summary;
    }

    public async Task<ChangeDecisionResponse> SaveAsync(
        Guid initiativeId,
        SaveChangeDecisionRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        var initiative = await _dbContext.Set<TransformationInitiative>()
            .SingleOrDefaultAsync(x => x.InitiativeId == initiativeId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"Initiative {initiativeId} was not found.");

        var version = initiative.CurrentDraftNarrativeVersionId is Guid versionId
            ? await _dbContext.Set<ChangeNarrativeVersion>()
                .SingleOrDefaultAsync(x => x.ChangeNarrativeVersionId == versionId && !x.IsDeleted, cancellationToken)
            : null;
        if (version is null)
        {
            throw new InvalidOperationException("Save the Narrative step before reviewing the initiative.");
        }

        var latestRecorded = await _dbContext.Set<ChangeDecision>()
            .Where(x => x.NarrativeVersionId == version.ChangeNarrativeVersionId && !x.IsDraft && !x.IsDeleted)
            .OrderByDescending(x => x.DecisionAtUtc)
            .FirstOrDefaultAsync(cancellationToken);
        if (latestRecorded is not null &&
            !request.IsDraft &&
            !await HasMaterialChangesSinceAsync(initiative, version, latestRecorded.DecisionAtUtc, cancellationToken))
        {
            throw new InvalidOperationException("A decision has already been recorded for this version. Review a new narrative version to supersede it.");
        }

        var review = await BuildSummaryAsync(initiative, version, cancellationToken);
        var reviewerIds = review.AuthorizedReviewers.Select(x => x.PersonId).ToHashSet();
        var ownerId = request.DecisionOwnerPersonId;
        if (!request.IsDraft && (!ownerId.HasValue || !reviewerIds.Contains(ownerId.Value)))
        {
            throw new InvalidOperationException("An authorized decision owner must be assigned before recording the decision.");
        }
        if (ownerId.HasValue && !reviewerIds.Contains(ownerId.Value))
        {
            throw new InvalidOperationException("The selected decision owner is not authorized for this initiative.");
        }

        var decisionType = request.DecisionTypeCode is null
            ? null
            : await _dbContext.Set<ChangeDecisionType>()
                .SingleOrDefaultAsync(x => x.Code == request.DecisionTypeCode, cancellationToken)
            ?? throw new InvalidOperationException($"Unknown decision type '{request.DecisionTypeCode}'.");

        ValidateRequest(request, review.ReadinessCode, decisionType?.Code);

        var now = DateTime.UtcNow;
        var draft = await _dbContext.Set<ChangeDecision>()
            .Include(x => x.Items)
            .SingleOrDefaultAsync(x =>
                x.NarrativeVersionId == version.ChangeNarrativeVersionId &&
                x.IsDraft &&
                !x.IsDeleted, cancellationToken);

        if (draft is not null)
            _dbContext.RemoveRange(draft.Items);

        if (draft is null)
        {
            draft = new ChangeDecision
            {
                ChangeDecisionId = Guid.NewGuid(),
                TenantId = initiative.TenantId,
                NarrativeVersionId = version.ChangeNarrativeVersionId,
                DecisionMakerTenantUserPersonId = actingPersonId,
                CreatedAtUtc = now,
                CreatedByPersonId = actingPersonId,
                CorrelationId = Guid.NewGuid(),
            };
            _dbContext.Add(draft);
        }

        draft.DecisionTypeId = decisionType?.TypeId;
        draft.DecisionType = decisionType;
        draft.DecisionMakerPersonId = ownerId;
        draft.DecisionAtUtc = now;
        draft.DecisionReason = request.Notes?.Trim() ?? (request.IsDraft ? null : "Approved for the reviewed initiative version.");
        draft.ReadinessStatusAtDecisionCode = review.ReadinessCode;
        draft.ResubmissionAllowed = request.ResubmissionAllowed;
        draft.IsDraft = request.IsDraft;
        draft.SupersedesDecisionId = latestRecorded?.ChangeDecisionId;
        draft.UpdatedAtUtc = now;
        draft.UpdatedByPersonId = actingPersonId;
        draft.DecisionMakerTenantUserPersonId = actingPersonId;

        draft.Conditions = null;
        draft.ConditionsDueDate = null;
        if (request.DecisionTypeCode == ChangeDecisionTypeCode.ConditionallyApprove && !request.IsDraft)
        {
            draft.Conditions = string.Join(Environment.NewLine, request.Items.Select(x => x.Description.Trim()));
            var dueDates = request.Items
                .Where(x => x.DueAtUtc.HasValue)
                .Select(x => DateOnly.FromDateTime(x.DueAtUtc!.Value))
                .ToList();
            draft.ConditionsDueDate = dueDates.Count > 0 ? dueDates.Min() : null;
        }

        var itemType = request.DecisionTypeCode == ChangeDecisionTypeCode.ReturnForChanges
            ? ChangeDecisionItemTypeCode.RequestedChange
            : ChangeDecisionItemTypeCode.Condition;
        foreach (var item in request.Items)
        {
            draft.Items.Add(new ChangeDecisionItem
            {
                ChangeDecisionItemId = Guid.NewGuid(),
                ItemTypeCode = itemType,
                Description = item.Description.Trim(),
                SourceStepCode = item.SourceStepCode,
                AssignedOwnerPersonId = item.AssignedOwnerPersonId,
                DueAtUtc = item.DueAtUtc,
                ResolutionRequirementCode = item.ResolutionRequirementCode,
                StatusCode = ChangeDecisionItemStatusCode.Open,
                CreatedAtUtc = now,
                UpdatedAtUtc = now,
            });
        }

        if (!request.IsDraft)
        {
            var statusCode = request.DecisionTypeCode switch
            {
                ChangeDecisionTypeCode.Approve => ChangeNarrativeStatusTypeCode.Approved,
                ChangeDecisionTypeCode.ConditionallyApprove => ChangeNarrativeStatusTypeCode.ConditionallyApproved,
                ChangeDecisionTypeCode.Reject or ChangeDecisionTypeCode.ReturnForChanges => ChangeNarrativeStatusTypeCode.Rejected,
                _ => ChangeNarrativeStatusTypeCode.Draft,
            };
            version.StatusTypeId = (await _dbContext.Set<ChangeNarrativeStatusType>()
                .SingleAsync(x => x.Code == statusCode, cancellationToken)).TypeId;
            version.UpdatedAtUtc = now;
            version.UpdatedByPersonId = actingPersonId;
            if (statusCode is ChangeNarrativeStatusTypeCode.Approved or ChangeNarrativeStatusTypeCode.ConditionallyApproved)
            {
                version.ApprovedAtUtc = now;
                version.ApprovedByPersonId = ownerId;
                initiative.CurrentApprovedNarrativeVersionId = version.ChangeNarrativeVersionId;
            }
            initiative.CurrentDraftNarrativeVersionId = null;
            initiative.UpdatedAtUtc = now;
            initiative.UpdatedByPersonId = actingPersonId;
        }

        _dbContext.Add(BuildAuditEvent(
            initiative.TenantId,
            draft.CorrelationId,
            actingPersonId,
            draft.ChangeDecisionId,
            request.IsDraft ? AuditOperationCode.Update : AuditOperationCode.Create,
            null,
            now));

        await _dbContext.SaveChangesAsync(cancellationToken);
        var names = await ResolveNamesAsync(
            request.Items.Select(x => x.AssignedOwnerPersonId).Where(x => x.HasValue).Select(x => x!.Value)
                .Concat(ownerId.HasValue ? [ownerId.Value] : []),
            cancellationToken);
        return ToResponse(draft, version.VersionNumber, names);
    }

    private async Task<ReviewDecisionSummary> BuildSummaryAsync(
        TransformationInitiative initiative,
        ChangeNarrativeVersion? version,
        CancellationToken cancellationToken)
    {
        var scopes = version is null
            ? []
            : await _dbContext.Set<ChangeScope>().AsNoTracking()
                .Where(x => x.NarrativeVersionId == version.ChangeNarrativeVersionId && !x.IsDeleted)
                .ToListAsync(cancellationToken);
        var impacts = version is null
            ? []
            : await _dbContext.Set<ChangeImpact>().AsNoTracking()
                .Where(x => x.NarrativeVersionId == version.ChangeNarrativeVersionId && !x.IsDeleted)
                .ToListAsync(cancellationToken);
        var behaviors = version is null
            ? []
            : await _dbContext.Set<TargetBehavior>().AsNoTracking()
                .Where(x => x.NarrativeVersionId == version.ChangeNarrativeVersionId && !x.IsDeleted)
                .ToListAsync(cancellationToken);
        var metrics = version is null
            ? []
            : await _dbContext.Set<OutcomeMetric>().AsNoTracking()
                .Include(x => x.RelatedChangeImpact)
                .Where(x => x.NarrativeVersionId == version.ChangeNarrativeVersionId && !x.IsDeleted)
                .ToListAsync(cancellationToken);
        var metricIds = metrics.Select(x => x.OutcomeMetricId).ToList();
        var plans = metricIds.Count == 0
            ? []
            : await _dbContext.Set<MetricEvidencePlan>().AsNoTracking()
                .Where(x => metricIds.Contains(x.OutcomeMetricId) && !x.IsDeleted)
                .ToListAsync(cancellationToken);
        var plansByMetric = plans.ToDictionary(x => x.OutcomeMetricId);
        var sourceSystemIds = metrics.Select(x => x.SourceSystemTypeId).Distinct().ToList();
        var sourceSystemNames = sourceSystemIds.Count == 0
            ? new Dictionary<short, string>()
            : await _dbContext.Set<SourceSystemType>()
                .AsNoTracking()
                .Where(x => sourceSystemIds.Contains(x.TypeId))
                .ToDictionaryAsync(x => x.TypeId, x => x.Name, cancellationToken);

        var result = new ReviewDecisionSummary
        {
            InitiativeId = initiative.InitiativeId,
            NarrativeVersionId = version?.ChangeNarrativeVersionId,
            NarrativeVersionNumber = version?.VersionNumber ?? 0,
            InitiativeName = initiative.InitiativeName,
            Change = Summary(initiative.SponsorPersonId.HasValue && initiative.TransformationLeadPersonId.HasValue,
                initiative.SponsorPersonId.HasValue ? "Sponsor assigned" : "Sponsor pending",
                initiative.TransformationLeadPersonId.HasValue ? "Transformation lead assigned" : "Transformation lead pending"),
            Narrative = Summary(version is not null, version?.ChangeStatement ?? "Save the Narrative step"),
            ScopeAndBehavior = Summary(scopes.Count > 0 && impacts.Count > 0 && behaviors.Count > 0,
                $"{scopes.Count} scope entries",
                $"{impacts.Count} impacts",
                $"{behaviors.Count} target behaviors"),
            SuccessMetrics = Summary(metrics.Count > 0,
                $"{metrics.Count(x => x.CategoryCode == OutcomeMetricCategoryCode.Business && !x.IsGuardrail)} Business Success metrics",
                $"{metrics.Count(x => x.CategoryCode == OutcomeMetricCategoryCode.Adoption && !x.IsGuardrail)} Adoption metrics",
                $"{metrics.Count(x => x.IsGuardrail)} Guardrails"),
            MeasurementPlan = Summary(metrics.Count > 0,
                $"{metrics.Count} metrics defined",
                "Measurement details are managed with each metric"),
            Metrics = new ReviewReadinessCounts
            {
                Total = metrics.Count,
                Business = metrics.Count(x => x.CategoryCode == OutcomeMetricCategoryCode.Business && !x.IsGuardrail),
                Adoption = metrics.Count(x => x.CategoryCode == OutcomeMetricCategoryCode.Adoption && !x.IsGuardrail),
                Guardrail = metrics.Count(x => x.IsGuardrail),
                Ready = metrics.Count(x => !string.IsNullOrWhiteSpace(x.Formula) && !string.IsNullOrWhiteSpace(x.UnitOfMeasure)),
                NeedsValidation = metrics.Count(x => x.InformationConfidenceTypeId == 1),
                NeedsSetup = 0,
                MissingPlans = 0,
            },
        };

        result.Gaps.AddRange(BuildGaps(
            initiative,
            version,
            scopes.Count,
            impacts.Count,
            behaviors,
            metrics,
            scopes,
            sourceSystemNames));
        result.ReadinessCode = result.Gaps.Any(x => x.Severity == "BLOCKING") ? NotReady :
            result.Gaps.Count > 0 ? ReadyWithConditions : Ready;
        var measuredScopeCount = scopes.Count(scope =>
            metrics.Any(metric => metric.RelatedChangeImpact?.ChangeScopeId == scope.ChangeScopeId));
        var missingMetricCount = scopes.Count - measuredScopeCount;
        var readinessDetail = $"Governance reviewed {scopes.Count} accepted changes, " +
            $"{metrics.Count} saved metrics, and {measuredScopeCount} measured changes. " +
            (missingMetricCount > 0
                ? $"{missingMetricCount} accepted change{(missingMetricCount == 1 ? string.Empty : "s")} still need a metric."
                : "Every accepted change has at least one metric.");
        result.ReadinessExplanation = result.ReadinessCode switch
        {
            Ready => $"The initiative is sufficiently defined and measurable to move forward. {readinessDetail}",
            ReadyWithConditions => $"The initiative can proceed if the identified conditions are accepted. {readinessDetail}",
            _ => $"Resolve the blocking gaps before recording full approval. {readinessDetail}",
        };
        result.AuthorizedReviewers = await BuildReviewersAsync(initiative, cancellationToken);
        return result;
    }

    private static List<ReviewDecisionGap> BuildGaps(
        TransformationInitiative initiative,
        ChangeNarrativeVersion? version,
        int scopeCount,
        int impactCount,
        IReadOnlyList<TargetBehavior> behaviors,
        IReadOnlyList<OutcomeMetric> metrics,
        IReadOnlyList<ChangeScope> scopes,
        IReadOnlyDictionary<short, string> sourceSystemNames)
    {
        var gaps = new List<ReviewDecisionGap>();
        void Add(
            string severity,
            string title,
            string explanation,
            string step,
            string resolution,
            string? verificationSource = null,
            string? collectionMethod = null) =>
            gaps.Add(new ReviewDecisionGap
            {
                Severity = severity,
                Title = title,
                Explanation = explanation,
                SourceStepCode = step,
                SuggestedResolution = resolution,
                VerificationSource = verificationSource,
                CollectionMethod = collectionMethod,
            });

        if (initiative.SponsorPersonId is null)
            Add("BLOCKING", "Sponsor not assigned", "The initiative does not have an authorized sponsor.", "change", "Assign a sponsor in the Change step.");
        if (version is null)
            Add("BLOCKING", "Narrative missing", "The initiative narrative has not been saved.", "narrative", "Complete and save the Narrative step.");
        if (scopeCount == 0 || impactCount == 0 || behaviors.Count == 0)
            Add("BLOCKING", "Scope and behavior definition incomplete", "Scope, impacts, or target behaviors are missing.", "scope", "Complete the Scope & Behavior step.");
        if (!metrics.Any(x => x.CategoryCode == OutcomeMetricCategoryCode.Business && !x.IsGuardrail))
            Add("BLOCKING", "Business Success metric missing", "There is no meaningful Business Success metric.", "metrics", "Add at least one Business Success metric.");
        if (behaviors.Count > 0 && !metrics.Any(x => x.CategoryCode == OutcomeMetricCategoryCode.Adoption && !x.IsGuardrail))
            Add("BLOCKING", "Adoption metric missing", "Target Behaviors exist without an Adoption metric.", "metrics", "Add an Adoption metric linked to the accepted target behaviors.");

        var linkedScopeIds = metrics
            .Where(x => x.RelatedChangeImpact is not null)
            .Select(x => x.RelatedChangeImpact!.ChangeScopeId)
            .ToHashSet();
        foreach (var scope in scopes.Where(x => !linkedScopeIds.Contains(x.ChangeScopeId)))
        {
            Add(
                "CONDITION",
                $"Metric missing: {scope.ScopeStatement}",
                "This accepted change does not yet have a metric measuring its success.",
                "metrics",
                "Select this Linked change in Success Metrics and add at least one metric.");
        }

        foreach (var metric in metrics)
        {
            if (!metric.MetricOwnerPersonId.HasValue)
                Add("ADVISORY", $"Metric owner pending: {metric.MetricName}", "The optional metric owner has not been assigned.", "metrics", "Assign an accountable metric owner when available.");
        }

        return gaps;
    }

    private async Task<List<ReviewDecisionReviewer>> BuildReviewersAsync(
        TransformationInitiative initiative,
        CancellationToken cancellationToken)
    {
        var sponsorIds = new List<Guid>();
        if (initiative.SponsorPersonId.HasValue) sponsorIds.Add(initiative.SponsorPersonId.Value);
        var primarySponsors = await _dbContext.Set<ChangeSponsor>()
            .AsNoTracking()
            .Where(x => x.InitiativeId == initiative.InitiativeId && !x.IsDeleted && x.SponsorshipRoleType.Code == "PRIMARY_SPONSOR")
            .Select(x => x.PersonId)
            .ToListAsync(cancellationToken);
        sponsorIds.AddRange(primarySponsors);
        var names = await ResolveNamesAsync(sponsorIds.Distinct(), cancellationToken);
        return sponsorIds.Distinct().Select(x => new ReviewDecisionReviewer
        {
            PersonId = x,
            DisplayName = names.GetValueOrDefault(x) ?? x.ToString(),
            Role = x == initiative.SponsorPersonId ? "Primary sponsor" : "Assigned sponsorship role",
        }).ToList();
    }

    private async Task<bool> HasMaterialChangesSinceAsync(
        TransformationInitiative initiative,
        ChangeNarrativeVersion? version,
        DateTime decisionAtUtc,
        CancellationToken cancellationToken)
    {
        if (version is null) return false;
        var maxTimes = new List<DateTime?>
        {
            initiative.UpdatedAtUtc,
            version.UpdatedAtUtc,
            await _dbContext.Set<ChangeScope>()
                .Where(x => x.NarrativeVersionId == version.ChangeNarrativeVersionId && !x.IsDeleted)
                .MaxAsync(x => (DateTime?)x.UpdatedAtUtc, cancellationToken),
            await _dbContext.Set<ChangeImpact>()
                .Where(x => x.NarrativeVersionId == version.ChangeNarrativeVersionId && !x.IsDeleted)
                .MaxAsync(x => (DateTime?)x.UpdatedAtUtc, cancellationToken),
            await _dbContext.Set<TargetBehavior>()
                .Where(x => x.NarrativeVersionId == version.ChangeNarrativeVersionId && !x.IsDeleted)
                .MaxAsync(x => (DateTime?)x.UpdatedAtUtc, cancellationToken),
            await _dbContext.Set<OutcomeMetric>()
                .Where(x => x.NarrativeVersionId == version.ChangeNarrativeVersionId && !x.IsDeleted)
                .MaxAsync(x => (DateTime?)x.UpdatedAtUtc, cancellationToken),
            await _dbContext.Set<MetricEvidencePlan>()
                .Where(x => x.NarrativeVersionId == version.ChangeNarrativeVersionId && !x.IsDeleted)
                .MaxAsync(x => (DateTime?)x.UpdatedAtUtc, cancellationToken),
        };
        return maxTimes.Where(x => x.HasValue).Any(x => x!.Value > decisionAtUtc.AddSeconds(1));
    }

    private async Task<Dictionary<Guid, string>> ResolveNamesAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken)
    {
        var list = ids.Distinct().ToList();
        return list.Count == 0
            ? []
            : await _dbContext.Set<Person>()
                .AsNoTracking()
                .Where(x => list.Contains(x.PersonId))
                .ToDictionaryAsync(x => x.PersonId, x => x.Email ?? x.PersonId.ToString(), cancellationToken);
    }

    private static ReviewStepSummary Summary(bool complete, params string[] details) => new()
    {
        StatusCode = complete ? "COMPLETE" : "INCOMPLETE",
        Details = details.Where(x => !string.IsNullOrWhiteSpace(x)).ToList(),
    };

    private static void ValidateRequest(SaveChangeDecisionRequest request, string readiness, string? decisionType)
    {
        if (request.IsDraft) return;
        if (decisionType is null) throw new InvalidOperationException("A decision is required.");
        if (decisionType == ChangeDecisionTypeCode.Approve && readiness != Ready)
            throw new InvalidOperationException("Approve is available only when readiness is Ready for decision.");
        if (decisionType == ChangeDecisionTypeCode.ConditionallyApprove)
        {
            if (readiness == NotReady) throw new InvalidOperationException("Approve with conditions cannot bypass blocking gaps.");
            if (request.Items.Count == 0 || request.Items.Any(x => string.IsNullOrWhiteSpace(x.Description)))
                throw new InvalidOperationException("At least one complete condition is required.");
            if (request.Items.Any(x => !x.AssignedOwnerPersonId.HasValue || string.IsNullOrWhiteSpace(x.ResolutionRequirementCode)))
                throw new InvalidOperationException("Every condition requires an owner and a resolution point.");
        }
        if (decisionType == ChangeDecisionTypeCode.ReturnForChanges &&
            (request.Items.Count == 0 || request.Items.Any(x => string.IsNullOrWhiteSpace(x.Description))))
            throw new InvalidOperationException("At least one requested change is required.");
        if (decisionType == ChangeDecisionTypeCode.ReturnForChanges &&
            request.Items.Any(x => string.IsNullOrWhiteSpace(x.SourceStepCode)))
            throw new InvalidOperationException("Every requested change requires a source step.");
        if ((decisionType is ChangeDecisionTypeCode.ReturnForChanges or ChangeDecisionTypeCode.Reject) &&
            string.IsNullOrWhiteSpace(request.Notes))
            throw new InvalidOperationException("Notes are required for this decision.");
    }

    private static ChangeDecisionResponse ToResponse(
        ChangeDecision decision,
        int versionNumber,
        IReadOnlyDictionary<Guid, string> names)
    {
        return new ChangeDecisionResponse
        {
            ChangeDecisionId = decision.ChangeDecisionId,
            NarrativeVersionId = decision.NarrativeVersionId,
            NarrativeVersionNumber = versionNumber,
            DecisionTypeCode = decision.DecisionType?.Code ?? string.Empty,
            DecisionTypeName = decision.DecisionType?.Name ?? "Draft",
            ReadinessStatusAtDecisionCode = decision.ReadinessStatusAtDecisionCode,
            DecisionOwnerPersonId = decision.DecisionMakerPersonId,
            DecisionOwnerDisplayName = decision.DecisionMakerPersonId is Guid owner && names.TryGetValue(owner, out var name)
                ? name
                : "Pending assignment",
            DecisionAtUtc = decision.DecisionAtUtc,
            DecisionReason = decision.DecisionReason ?? string.Empty,
            ResubmissionAllowed = decision.ResubmissionAllowed,
            IsDraft = decision.IsDraft,
            Items = decision.Items.Select(item => new ChangeDecisionItemResponse
            {
                ChangeDecisionItemId = item.ChangeDecisionItemId,
                ItemTypeCode = item.ItemTypeCode,
                Description = item.Description,
                SourceStepCode = item.SourceStepCode,
                AssignedOwnerPersonId = item.AssignedOwnerPersonId,
                AssignedOwnerDisplayName = item.AssignedOwnerPersonId is Guid assigned && names.TryGetValue(assigned, out var ownerName)
                    ? ownerName
                    : null,
                DueAtUtc = item.DueAtUtc,
                ResolutionRequirementCode = item.ResolutionRequirementCode,
                StatusCode = item.StatusCode,
            }).ToList(),
        };
    }

    private static AuditEvent BuildAuditEvent(
        Guid tenantId,
        Guid correlationId,
        Guid actingPersonId,
        Guid entityId,
        string operationCode,
        string? valuesJson,
        DateTime occurredAtUtc) => new()
    {
        AuditEventId = Guid.NewGuid(),
        TenantId = tenantId,
        CorrelationId = correlationId,
        ActorType = AuditActorType.User,
        ActorTenantUserPersonId = actingPersonId,
        EntityType = nameof(ChangeDecision),
        EntityId = entityId,
        OperationCode = operationCode,
        BeforeValuesJson = null,
        AfterValuesJson = valuesJson is null ? "{}" : valuesJson,
        OccurredAtUtc = occurredAtUtc,
    };
}
