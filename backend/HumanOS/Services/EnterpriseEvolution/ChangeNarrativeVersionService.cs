using HumanOS.Contracts.EnterpriseEvolution;
using HumanOS.Data;
using HumanOS.EnterpriseEvolution.Audit.Models;
using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using HumanOS.EnterpriseEvolution.Transformation.Models;
using Microsoft.EntityFrameworkCore;

namespace HumanOS.Services.EnterpriseEvolution;

/// <summary>CRUD for the current DRAFT <see cref="ChangeNarrativeVersion"/> of an
/// initiative — MVP Workflow Step 2 ("Create draft narrative"). Submitting for
/// review / recording an approval decision are separate, later workflow steps
/// (ChangeDecision) and are not implemented here.
///
/// MVP simplification: the wizard only ever edits ONE draft version at a time
/// (the row pointed to by <see cref="TransformationInitiative.CurrentDraftNarrativeVersionId"/>).
/// Creating a new version after one is APPROVED/SUPERSEDED is a future workflow
/// step, not part of this service yet.</summary>
public sealed class ChangeNarrativeVersionService
{
    private readonly HumanOsDbContext _dbContext;

    public ChangeNarrativeVersionService(HumanOsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<ChangeNarrativeVersionResponse?> GetDraftByInitiativeIdAsync(
        Guid initiativeId,
        CancellationToken cancellationToken = default)
    {
        var row = await QueryWithLookups()
            .Where(x => x.Version.InitiativeId == initiativeId && !x.Version.IsDeleted)
            .OrderByDescending(x => x.Version.VersionNumber)
            .FirstOrDefaultAsync(cancellationToken);

        return row is null ? null : ToResponse(row);
    }

    /// <summary>Creates the v1 draft if the initiative has none yet, otherwise
    /// updates the existing DRAFT version in place. Both paths write an
    /// AuditEvent in the same transaction as the business row(s).</summary>
    public async Task<ChangeNarrativeVersionResponse> SaveDraftAsync(
        Guid initiativeId,
        SaveChangeNarrativeVersionRequest request,
        Guid actingPersonId,
        CancellationToken cancellationToken = default)
    {
        ValidateRequest(request);

        var initiative = await _dbContext.Set<TransformationInitiative>()
            .SingleOrDefaultAsync(x => x.InitiativeId == initiativeId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"Initiative {initiativeId} was not found.");

        var now = DateTime.UtcNow;

        var existingDraft = initiative.CurrentDraftNarrativeVersionId is Guid draftId
            ? await _dbContext.Set<ChangeNarrativeVersion>()
                .SingleOrDefaultAsync(x => x.ChangeNarrativeVersionId == draftId && !x.IsDeleted, cancellationToken)
            : null;

        var informationConfidenceTypeId = request.InformationConfidenceTypeId
            ?? (await _dbContext.Set<InformationConfidenceType>()
                .AsNoTracking()
                .SingleAsync(t => t.Code == InformationConfidenceTypeCode.Preliminary, cancellationToken)).TypeId;

        if (existingDraft is not null)
        {
            var beforeJson = SerializeSnapshot(existingDraft);

            existingDraft.ChangeStatement = request.ChangeStatement.Trim();
            existingDraft.NotChangingStatement = NullIfBlank(request.NotChangingStatement);
            existingDraft.WhyNow = request.WhyNow.Trim();
            existingDraft.ProblemOpportunity = request.ProblemOpportunity.Trim();
            existingDraft.AudienceMessage = NullIfBlank(request.AudienceMessage);
            existingDraft.AssumptionsJson = NullIfBlank(request.AssumptionsJson);
            existingDraft.ConstraintsJson = NullIfBlank(request.ConstraintsJson);
            existingDraft.OpenQuestionsJson = NullIfBlank(request.OpenQuestionsJson);
            existingDraft.InformationConfidenceTypeId = informationConfidenceTypeId;
            existingDraft.UpdatedAtUtc = now;
            existingDraft.UpdatedByPersonId = actingPersonId;

            _dbContext.Add(BuildAuditEvent(
                initiative.TenantId, existingDraft.CorrelationId, actingPersonId, existingDraft.ChangeNarrativeVersionId,
                AuditOperationCode.Update, beforeJson, SerializeSnapshot(existingDraft), now));

            await _dbContext.SaveChangesAsync(cancellationToken);
            return (await GetDraftByInitiativeIdAsync(initiativeId, cancellationToken))!;
        }

        var draftStatus = await _dbContext.Set<ChangeNarrativeStatusType>()
            .AsNoTracking()
            .SingleAsync(t => t.Code == ChangeNarrativeStatusTypeCode.Draft, cancellationToken);
        var previousVersion = await _dbContext.Set<ChangeNarrativeVersion>()
            .AsNoTracking()
            .Where(x => x.InitiativeId == initiativeId && !x.IsDeleted)
            .OrderByDescending(x => x.VersionNumber)
            .FirstOrDefaultAsync(cancellationToken);

        var correlationId = Guid.NewGuid();
        var version = new ChangeNarrativeVersion
        {
            ChangeNarrativeVersionId = Guid.NewGuid(),
            TenantId = initiative.TenantId,
            InitiativeId = initiativeId,
            VersionNumber = (previousVersion?.VersionNumber ?? 0) + 1,
            StatusTypeId = draftStatus.TypeId,
            ChangeStatement = request.ChangeStatement.Trim(),
            NotChangingStatement = NullIfBlank(request.NotChangingStatement),
            WhyNow = request.WhyNow.Trim(),
            ProblemOpportunity = request.ProblemOpportunity.Trim(),
            AudienceMessage = NullIfBlank(request.AudienceMessage),
            AssumptionsJson = NullIfBlank(request.AssumptionsJson),
            ConstraintsJson = NullIfBlank(request.ConstraintsJson),
            OpenQuestionsJson = NullIfBlank(request.OpenQuestionsJson),
            InformationConfidenceTypeId = informationConfidenceTypeId,
            SupersedesVersionId = previousVersion?.ChangeNarrativeVersionId,
            CreatedAtUtc = now,
            CreatedByPersonId = actingPersonId,
            UpdatedAtUtc = now,
            UpdatedByPersonId = actingPersonId,
            CorrelationId = correlationId,
            IsDeleted = false,
        };

        _dbContext.Add(version);
        initiative.CurrentDraftNarrativeVersionId = version.ChangeNarrativeVersionId;
        initiative.UpdatedAtUtc = now;
        initiative.UpdatedByPersonId = actingPersonId;

        _dbContext.Add(BuildAuditEvent(
            initiative.TenantId, correlationId, actingPersonId, version.ChangeNarrativeVersionId,
            AuditOperationCode.Create, beforeValuesJson: null, SerializeSnapshot(version), now));

        await _dbContext.SaveChangesAsync(cancellationToken);
        return (await GetDraftByInitiativeIdAsync(initiativeId, cancellationToken))!;
    }

    /*
     * Internal helpers
     */

    private IQueryable<VersionWithLookups> QueryWithLookups()
    {
        return _dbContext.Set<ChangeNarrativeVersion>()
            .AsNoTracking()
            .Select(v => new VersionWithLookups
            {
                Version = v,
                StatusCode = v.StatusType.Code,
                StatusName = v.StatusType.Name,
                InformationConfidenceCode = v.InformationConfidenceType.Code,
            });
    }

    private static void ValidateRequest(SaveChangeNarrativeVersionRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.ChangeStatement) || request.ChangeStatement.Trim().Length < 20)
        {
            throw new InvalidOperationException("ChangeStatement must be at least 20 characters.");
        }

        if (string.IsNullOrWhiteSpace(request.WhyNow) || request.WhyNow.Trim().Length < 20)
        {
            throw new InvalidOperationException("WhyNow must be at least 20 characters.");
        }

        if (string.IsNullOrWhiteSpace(request.ProblemOpportunity) || request.ProblemOpportunity.Trim().Length < 20)
        {
            throw new InvalidOperationException("ProblemOpportunity must be at least 20 characters.");
        }
    }

    private static AuditEvent BuildAuditEvent(
        Guid tenantId,
        Guid correlationId,
        Guid actingPersonId,
        Guid entityId,
        string operationCode,
        string? beforeValuesJson,
        string? afterValuesJson,
        DateTime occurredAtUtc)
    {
        return new AuditEvent
        {
            AuditEventId = Guid.NewGuid(),
            TenantId = tenantId,
            CorrelationId = correlationId,
            ActorType = AuditActorType.User,
            ActorTenantUserPersonId = actingPersonId,
            EntityType = nameof(ChangeNarrativeVersion),
            EntityId = entityId,
            OperationCode = operationCode,
            BeforeValuesJson = beforeValuesJson,
            AfterValuesJson = afterValuesJson,
            OccurredAtUtc = occurredAtUtc,
        };
    }

    private static string SerializeSnapshot(ChangeNarrativeVersion version)
    {
        return System.Text.Json.JsonSerializer.Serialize(new
        {
            version.VersionNumber,
            version.StatusTypeId,
            version.ChangeStatement,
            version.NotChangingStatement,
            version.WhyNow,
            version.ProblemOpportunity,
            version.AudienceMessage,
            version.InformationConfidenceTypeId,
            version.IsDeleted,
        });
    }

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static ChangeNarrativeVersionResponse ToResponse(VersionWithLookups row)
    {
        var v = row.Version;
        return new ChangeNarrativeVersionResponse
        {
            ChangeNarrativeVersionId = v.ChangeNarrativeVersionId,
            TenantId = v.TenantId,
            InitiativeId = v.InitiativeId,
            VersionNumber = v.VersionNumber,
            StatusTypeId = v.StatusTypeId,
            StatusCode = row.StatusCode,
            StatusName = row.StatusName,
            ChangeStatement = v.ChangeStatement,
            NotChangingStatement = v.NotChangingStatement,
            WhyNow = v.WhyNow,
            ProblemOpportunity = v.ProblemOpportunity,
            AudienceMessage = v.AudienceMessage,
            AssumptionsJson = v.AssumptionsJson,
            ConstraintsJson = v.ConstraintsJson,
            OpenQuestionsJson = v.OpenQuestionsJson,
            InformationConfidenceTypeId = v.InformationConfidenceTypeId,
            InformationConfidenceCode = row.InformationConfidenceCode,
            CreatedAtUtc = v.CreatedAtUtc,
            UpdatedAtUtc = v.UpdatedAtUtc,
        };
    }

    private sealed class VersionWithLookups
    {
        public ChangeNarrativeVersion Version { get; set; } = null!;
        public string StatusCode { get; set; } = null!;
        public string StatusName { get; set; } = null!;
        public string InformationConfidenceCode { get; set; } = null!;
    }
}
