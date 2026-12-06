using System.Text.RegularExpressions;
using HumanOS.Data;
using HumanOS.EnterpriseEvolution.ChangeNarrative.Models;
using HumanOS.EnterpriseEvolution.Transformation.Models;
using HumanOS.Models.People;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace HumanOS.Services.EnterpriseEvolution;

public sealed class EnterpriseEvolutionJourneyPdfService
{
    private readonly HumanOsDbContext _dbContext;

    public EnterpriseEvolutionJourneyPdfService(HumanOsDbContext dbContext)
    {
        _dbContext = dbContext;
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public async Task<(byte[] Bytes, string FileName)> GenerateAsync(
        Guid initiativeId,
        CancellationToken cancellationToken = default)
    {
        var initiative = await _dbContext.Set<TransformationInitiative>()
            .AsNoTracking()
            .Include(x => x.StatusType)
            .Include(x => x.LifecycleStageType)
            .Include(x => x.SponsorPerson)
            .Include(x => x.TransformationLeadPerson)
            .Include(x => x.RequestingDepartment)
            .SingleOrDefaultAsync(x => x.InitiativeId == initiativeId && !x.IsDeleted, cancellationToken)
            ?? throw new InvalidOperationException($"Initiative {initiativeId} was not found.");

        var reviewedVersionId = initiative.CurrentDraftNarrativeVersionId ?? initiative.CurrentApprovedNarrativeVersionId;
        var version = reviewedVersionId is Guid versionId
            ? await _dbContext.Set<ChangeNarrativeVersion>()
                .AsNoTracking()
                .Include(x => x.StatusType)
                .SingleOrDefaultAsync(x => x.ChangeNarrativeVersionId == versionId && !x.IsDeleted, cancellationToken)
            : await _dbContext.Set<ChangeNarrativeVersion>()
                .AsNoTracking()
                .Include(x => x.StatusType)
                .Where(x => x.InitiativeId == initiativeId && !x.IsDeleted)
                .OrderByDescending(x => x.VersionNumber)
                .FirstOrDefaultAsync(cancellationToken);

        var scopes = version is null
            ? []
            : await _dbContext.Set<ChangeScope>()
                .AsNoTracking()
                .Include(x => x.ScopeType)
                .Include(x => x.InclusionType)
                .Include(x => x.ChangeType)
                .Where(x => x.NarrativeVersionId == version.ChangeNarrativeVersionId && !x.IsDeleted)
                .OrderBy(x => x.ScopeType.SortOrder)
                .ThenBy(x => x.ScopeStatement)
                .ToListAsync(cancellationToken);
        var impacts = version is null
            ? []
            : await _dbContext.Set<ChangeImpact>()
                .AsNoTracking()
                .Include(x => x.ImpactType)
                .Where(x => x.NarrativeVersionId == version.ChangeNarrativeVersionId && !x.IsDeleted)
                .OrderBy(x => x.ImpactType.SortOrder)
                .ToListAsync(cancellationToken);
        var behaviors = version is null
            ? []
            : await _dbContext.Set<TargetBehavior>()
                .AsNoTracking()
                .Include(x => x.ActorRole)
                .Where(x => x.NarrativeVersionId == version.ChangeNarrativeVersionId && !x.IsDeleted)
                .OrderBy(x => x.BehaviorCode)
                .ToListAsync(cancellationToken);
        var metrics = version is null
            ? []
            : await _dbContext.Set<OutcomeMetric>()
                .AsNoTracking()
                .Include(x => x.SourceSystemType)
                .Include(x => x.MetricOwnerPerson)
                .Include(x => x.DataOwnerPerson)
                .Include(x => x.ValidationOwnerPerson)
                .Where(x => x.NarrativeVersionId == version.ChangeNarrativeVersionId && !x.IsDeleted)
                .OrderBy(x => x.OutcomeCode)
                .ToListAsync(cancellationToken);
        var plans = version is null
            ? []
            : await _dbContext.Set<MetricEvidencePlan>()
                .AsNoTracking()
                .Where(x => x.NarrativeVersionId == version.ChangeNarrativeVersionId && !x.IsDeleted)
                .ToListAsync(cancellationToken);
        var decisions = version is null
            ? []
            : await _dbContext.Set<ChangeDecision>()
                .AsNoTracking()
                .Include(x => x.DecisionType)
                .Include(x => x.DecisionMakerPerson)
                .Include(x => x.Items)
                .ThenInclude(x => x.AssignedOwnerPerson)
                .Where(x => x.NarrativeVersionId == version.ChangeNarrativeVersionId && !x.IsDeleted)
                .OrderByDescending(x => x.DecisionAtUtc)
                .ToListAsync(cancellationToken);

        var plansByMetric = plans.ToDictionary(x => x.OutcomeMetricId);
        var fileName = $"{Slug(initiative.InitiativeName)}-journey-v{version?.VersionNumber ?? 0}.pdf";

        var bytes = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(32);
                page.DefaultTextStyle(x => x.FontSize(9.5f).FontColor(Colors.Grey.Darken4));

                page.Header().Row(row =>
                {
                    row.RelativeItem().Column(col =>
                    {
                        col.Item().Text("ENGRAMSIQ ENTERPRISE").FontSize(9).SemiBold().FontColor(Colors.Indigo.Medium);
                        col.Item().Text(Clean(initiative.InitiativeName)).FontSize(17).Bold().FontColor(Colors.BlueGrey.Darken3);
                    });
                    row.ConstantItem(90).AlignRight().Text($"JOURNEY v{version?.VersionNumber ?? 0}")
                        .FontSize(10).Bold().FontColor(Colors.Purple.Medium);
                });

                page.Footer().AlignCenter().Text(text =>
                {
                    text.Span("Enterprise Evolution • Generated ").FontColor(Colors.Grey.Darken1);
                    text.Span(DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm 'UTC'")).FontColor(Colors.Grey.Darken1);
                    text.Span("  |  Page ");
                    text.CurrentPageNumber();
                    text.Span(" of ");
                    text.TotalPages();
                });

                page.Content().Column(column =>
                {
                    column.Spacing(7);
                    RenderCover(column, initiative, version);
                    RenderIndex(column);
                    RenderSectionStart(column, 1, "Change", Colors.Indigo.Medium);
                    RenderKeyValueGrid(column, [
                        ("Initiative number", initiative.InitiativeNumber),
                        ("Status", initiative.StatusType.Name),
                        ("Lifecycle stage", initiative.LifecycleStageType.Name),
                        ("Sponsor", DisplayName(initiative.SponsorPerson)),
                        ("Transformation lead", DisplayName(initiative.TransformationLeadPerson)),
                        ("Requesting department", initiative.RequestingDepartment?.Name),
                        ("Proposed start", FormatDate(initiative.ProposedStartDate)),
                        ("Target effective date", FormatDate(initiative.TargetEffectiveDate)),
                        ("Benefit realization", FormatDate(initiative.BenefitRealizationDate)),
                        ("Summary", initiative.Summary),
                    ], Colors.Indigo.Lighten5);

                    RenderSectionStart(column, 2, "Narrative", Colors.Purple.Medium);
                    if (version is null)
                    {
                        RenderEmpty(column, "Narrative has not been saved.");
                    }
                    else
                    {
                        RenderKeyValueGrid(column, [
                            ("Version", version.VersionNumber.ToString()),
                            ("Narrative status", version.StatusType.Name),
                            ("What is changing", version.ChangeStatement),
                            ("What is not changing", version.NotChangingStatement),
                            ("Why now", version.WhyNow),
                            ("Problem or opportunity", version.ProblemOpportunity),
                            ("Audience message", version.AudienceMessage),
                            ("Assumptions", version.AssumptionsJson),
                            ("Constraints", version.ConstraintsJson),
                            ("Open questions", version.OpenQuestionsJson),
                        ], Colors.Purple.Lighten5);
                    }

                    RenderSectionStart(column, 3, "Scope & Behavior", Colors.Teal.Medium);
                    RenderSubheading(column, "Scope boundaries");
                    if (scopes.Count == 0) RenderEmpty(column, "No scope entries saved.");
                    foreach (var scope in scopes)
                    {
                        RenderCard(column, scope.ScopeStatement,
                            $"{scope.ScopeType.Name} • {scope.InclusionType.Name}" +
                            (scope.ChangeType is null ? string.Empty : $" • {scope.ChangeType.Name}"),
                            Colors.Teal.Lighten5);
                    }
                    RenderSubheading(column, "Impacts");
                    if (impacts.Count == 0) RenderEmpty(column, "No impacts saved.");
                    foreach (var impact in impacts)
                        RenderCard(column, impact.ImpactStatement, impact.ImpactType.Name, Colors.Cyan.Lighten5);
                    RenderSubheading(column, "Target behaviors");
                    if (behaviors.Count == 0) RenderEmpty(column, "No target behaviors saved.");
                    foreach (var behavior in behaviors)
                    {
                        RenderCard(column, behavior.BehaviorStatement,
                            $"{behavior.BehaviorCode} • {behavior.ActorRole?.Title ?? "Role pending"}",
                            Colors.Blue.Lighten5,
                            [
                                ("Trigger", behavior.TriggerStatement),
                                ("Expected output", behavior.ExpectedOutput),
                                ("Standard", behavior.StandardStatement),
                                ("Avoid", behavior.AntiBehaviorStatement),
                                ("Evidence rule", behavior.EvidenceRule),
                            ]);
                    }

                    RenderSectionStart(column, 4, "Success Metrics", Colors.Orange.Medium);
                    if (metrics.Count == 0) RenderEmpty(column, "No success metrics saved.");
                    foreach (var metric in metrics)
                    {
                        var category = metric.IsGuardrail
                            ? "Guardrail"
                            : metric.CategoryCode == OutcomeMetricCategoryCode.Adoption ? "Adoption" : "Business Success";
                        RenderCard(column, metric.MetricName, $"{category} • {metric.OutcomeCode} • {metric.ApprovalStatusCode}", Colors.Orange.Lighten5,
                        [
                            ("Outcome", metric.OutcomeStatement),
                            ("Formula", metric.Formula),
                            ("Target", metric.TargetNumericValue?.ToString() ?? metric.TargetTextValue),
                            ("Timing", metric.MeasurementTiming),
                            ("Population", metric.PopulationDescription),
                            ("Verification source", metric.SourceRecordKey ?? metric.SourceSystemType.Name),
                            ("Data owner", DisplayName(metric.DataOwnerPerson)),
                            ("Metric owner", DisplayName(metric.MetricOwnerPerson)),
                            ("Validation owner", DisplayName(metric.ValidationOwnerPerson)),
                            ("Guardrail range", metric.IsGuardrail
                                ? $"{metric.GuardrailMinValue ?? "—"} to {metric.GuardrailMaxValue ?? "—"}"
                                : null),
                        ]);
                    }

                    RenderSectionStart(column, 5, "Measurement & Evidence Plan", Colors.Green.Medium);
                    if (metrics.Count == 0) RenderEmpty(column, "No metrics available for an evidence plan.");
                    foreach (var metric in metrics)
                    {
                        plansByMetric.TryGetValue(metric.OutcomeMetricId, out var plan);
                        RenderCard(
                            column,
                            metric.MetricName,
                            plan?.ReadinessStatusCode.Replace('_', ' ') ?? "NEEDS SETUP — plan not saved",
                            plan is null ? Colors.Red.Lighten5 : Colors.Green.Lighten5,
                            [
                                ("Verification source", metric.SourceRecordKey ?? metric.SourceSystemType.Name),
                                ("Collection method", plan?.CollectionMethodCode.Replace('_', ' ')),
                                ("Collection details", plan?.CollectionMethodNotes),
                                ("Expected evidence", plan?.ExpectedEvidence),
                                ("Readiness notes", plan?.ReadinessNotes),
                            ]);
                    }

                    RenderSectionStart(column, 6, "Review & Decision", Colors.Red.Medium);
                    if (decisions.Count == 0)
                    {
                        RenderEmpty(column, "No decision has been saved for this version.");
                    }
                    foreach (var decision in decisions)
                    {
                        RenderCard(column,
                            decision.IsDraft ? "Saved decision draft" : decision.DecisionType?.Name ?? "Decision",
                            $"{DisplayName(decision.DecisionMakerPerson)} • {decision.DecisionAtUtc:yyyy-MM-dd HH:mm} UTC",
                            decision.IsDraft ? Colors.Amber.Lighten5 : Colors.Red.Lighten5,
                            [
                                ("Readiness at decision", decision.ReadinessStatusAtDecisionCode),
                                ("Notes", decision.DecisionReason),
                                ("Resubmission allowed", decision.ResubmissionAllowed?.ToString()),
                                ("Conditions / requested changes", string.Join(
                                    Environment.NewLine,
                                    decision.Items.Select(x =>
                                        $"• {x.Description} [{x.StatusCode}]" +
                                        $" — Owner: {DisplayName(x.AssignedOwnerPerson)}" +
                                        (x.DueAtUtc.HasValue ? $", due {x.DueAtUtc:yyyy-MM-dd}" : string.Empty)))),
                            ]);
                    }
                });
            });
        }).GeneratePdf();

        return (bytes, fileName);
    }

    private static void RenderCover(ColumnDescriptor column, TransformationInitiative initiative, ChangeNarrativeVersion? version)
    {
        column.Item().PaddingTop(16).PaddingBottom(18).Background(Colors.Indigo.Lighten5).Border(1).BorderColor(Colors.Indigo.Lighten2).Padding(20).Column(cover =>
        {
            cover.Item().Text("ENTERPRISE EVOLUTION JOURNEY").FontSize(11).SemiBold().FontColor(Colors.Indigo.Medium);
            cover.Item().PaddingTop(5).Text(Clean(initiative.InitiativeName)).FontSize(25).Bold().FontColor(Colors.BlueGrey.Darken3);
            cover.Item().PaddingTop(7).Text(Clean(initiative.Summary) ?? "A consolidated record of the saved change-management journey.")
                .FontSize(11).FontColor(Colors.Grey.Darken2);
            cover.Item().PaddingTop(10).Text(
                $"Initiative {initiative.InitiativeNumber} • {initiative.StatusType.Name} • {initiative.LifecycleStageType.Name} • Narrative v{version?.VersionNumber ?? 0}")
                .FontSize(9).FontColor(Colors.Grey.Darken1);
        });
    }

    private static void RenderIndex(ColumnDescriptor column)
    {
        column.Item().PaddingTop(8).Text("Index").FontSize(17).Bold().FontColor(Colors.BlueGrey.Darken3);
        var sections = new[]
        {
            ("1", "Change", "Identity, sponsorship and timeline", Colors.Indigo.Medium),
            ("2", "Narrative", "Purpose and change story", Colors.Purple.Medium),
            ("3", "Scope & Behavior", "Boundaries, impacts and target behaviors", Colors.Teal.Medium),
            ("4", "Success Metrics", "Business, Adoption and Guardrail measures", Colors.Orange.Medium),
            ("5", "Measurement & Evidence Plan", "Verification sources and collection methods", Colors.Green.Medium),
            ("6", "Review & Decision", "Readiness and governance decision", Colors.Red.Medium),
        };
        foreach (var (number, title, description, color) in sections)
        {
            column.Item().PaddingVertical(3).Row(row =>
            {
                row.ConstantItem(28).Height(28).Background(color).AlignCenter().AlignMiddle().Text(number).FontColor(Colors.White).Bold();
                row.RelativeItem().PaddingLeft(8).Column(item =>
                {
                    item.Item().Text(title).Bold().FontColor(Colors.BlueGrey.Darken3);
                    item.Item().Text(description).FontSize(8).FontColor(Colors.Grey.Darken1);
                });
            });
        }
        column.Item().PaddingTop(7).LineHorizontal(1).LineColor(Colors.Grey.Lighten2);
    }

    private static void RenderSectionStart(ColumnDescriptor column, int number, string title, string color)
    {
        column.Item().PageBreak();
        column.Item().Background(color).Padding(10).Row(row =>
        {
            row.ConstantItem(34).AlignMiddle().Text(number.ToString()).FontSize(20).Bold().FontColor(Colors.White);
            row.RelativeItem().AlignMiddle().Text(title).FontSize(17).Bold().FontColor(Colors.White);
        });
    }

    private static void RenderSubheading(ColumnDescriptor column, string title)
    {
        column.Item().PaddingTop(6).Text(title).FontSize(12).Bold().FontColor(Colors.BlueGrey.Darken3);
    }

    private static void RenderKeyValueGrid(ColumnDescriptor column, (string Key, string? Value)[] values, string background)
    {
        column.Item().Background(background).Border(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(10).Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(1);
                columns.RelativeColumn(3);
            });
            foreach (var (key, value) in values)
            {
                table.Cell().Padding(4).BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Text(key).SemiBold().FontColor(Colors.BlueGrey.Darken2);
                table.Cell().Padding(4).BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Text(Clean(value) ?? "—");
            }
        });
    }

    private static void RenderCard(
        ColumnDescriptor column,
        string title,
        string subtitle,
        string background,
        (string Key, string? Value)[]? details = null)
    {
        column.Item().PaddingTop(4).Background(background).Border(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(10).Column(card =>
        {
            card.Item().Text(Clean(title) ?? "Untitled").FontSize(11).Bold().FontColor(Colors.BlueGrey.Darken3);
            card.Item().PaddingTop(2).Text(Clean(subtitle) ?? "—").FontSize(8).FontColor(Colors.Grey.Darken1);
            if (details is null) return;
            foreach (var (key, value) in details.Where(x => !string.IsNullOrWhiteSpace(Clean(x.Value))))
            {
                card.Item().PaddingTop(4).Text(text =>
                {
                    text.Span($"{key}: ").SemiBold();
                    text.Span(Clean(value) ?? string.Empty);
                });
            }
        });
    }

    private static void RenderEmpty(ColumnDescriptor column, string text)
    {
        column.Item().Padding(8).Background(Colors.Grey.Lighten5).Text(text).Italic().FontColor(Colors.Grey.Darken1);
    }

    private static string? DisplayName(Person? person) => person?.Email ?? person?.PersonId.ToString();

    private static string? FormatDate(DateOnly? value) => value?.ToString("yyyy-MM-dd");

    private static string? Clean(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return Regex.Replace(value, "<[^>]+>", " ").Trim();
    }

    private static string Slug(string value)
    {
        var safe = Regex.Replace(Clean(value) ?? "initiative", "[^A-Za-z0-9-_]+", "-").Trim('-');
        return string.IsNullOrWhiteSpace(safe) ? "enterprise-evolution" : safe;
    }
}
