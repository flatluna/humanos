using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddChangeCultureContext : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_CulturePrincipleBehavior_BehaviorType",
                schema: "dbo",
                table: "CulturePrincipleBehavior");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ChangeDecision_Conditions_RequiredForConditionalApprove",
                schema: "cm",
                table: "ChangeDecision");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ChangeDecision_DecisionReason_NotEmpty",
                schema: "cm",
                table: "ChangeDecision");

            migrationBuilder.AddColumn<string>(
                name: "EditedByEmail",
                table: "StructuredLearningSectionTextVersions",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EditedByEmail",
                schema: "dbo",
                table: "StructuredLearningIllustration",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceDocumentFileName",
                schema: "dbo",
                table: "StructuredLearningDocument",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceDocumentStoragePath",
                schema: "dbo",
                table: "StructuredLearningDocument",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AuthorPersonId",
                schema: "dbo",
                table: "ProcessDocument",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedByPersonId",
                schema: "dbo",
                table: "ProcessDocument",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DocumentType",
                schema: "dbo",
                table: "ProcessDocument",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "BusinessProcess");

            migrationBuilder.AddColumn<string>(
                name: "AdoptionDimensionCode",
                schema: "cm",
                table: "OutcomeMetric",
                type: "varchar(20)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ApprovalStatusCode",
                schema: "cm",
                table: "OutcomeMetric",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "DRAFT");

            migrationBuilder.AddColumn<string>(
                name: "CategoryCode",
                schema: "cm",
                table: "OutcomeMetric",
                type: "varchar(20)",
                nullable: false,
                defaultValue: "BUSINESS");

            migrationBuilder.AddColumn<string>(
                name: "GuardrailMaxValue",
                schema: "cm",
                table: "OutcomeMetric",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GuardrailMinValue",
                schema: "cm",
                table: "OutcomeMetric",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MeasurementTiming",
                schema: "cm",
                table: "OutcomeMetric",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MetricOwnerPersonId",
                schema: "cm",
                table: "OutcomeMetric",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ValidationOwnerPersonId",
                schema: "cm",
                table: "OutcomeMetric",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AlterColumn<short>(
                name: "DecisionTypeId",
                schema: "cm",
                table: "ChangeDecision",
                type: "smallint",
                nullable: true,
                oldClrType: typeof(short),
                oldType: "smallint");

            migrationBuilder.AlterColumn<string>(
                name: "DecisionReason",
                schema: "cm",
                table: "ChangeDecision",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(2000)",
                oldMaxLength: 2000);

            migrationBuilder.AddColumn<bool>(
                name: "IsDraft",
                schema: "cm",
                table: "ChangeDecision",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ReadinessStatusAtDecisionCode",
                schema: "cm",
                table: "ChangeDecision",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ResubmissionAllowed",
                schema: "cm",
                table: "ChangeDecision",
                type: "bit",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AdoptionPlan",
                schema: "cm",
                columns: table => new
                {
                    AdoptionPlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NarrativeVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TargetBehaviorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdoptionMetricId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SupportTypeCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    SupportSummary = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ResponseOwnerPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ResponseOwnerRoleCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    ReadinessStatusCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "incomplete"),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    PlannedCapabilitySignal = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    PlannedMotivationSignal = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    PlannedBarrierSource = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CorrelationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWID()"),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    DeletedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdoptionPlan", x => x.AdoptionPlanId);
                    table.CheckConstraint("CK_AdoptionPlan_DeletedState", "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
                    table.CheckConstraint("CK_AdoptionPlan_ReadinessStatusCode_NotEmpty", "LEN(TRIM([ReadinessStatusCode])) > 0");
                    table.CheckConstraint("CK_AdoptionPlan_SupportTypeCode_NotEmpty", "LEN(TRIM([SupportTypeCode])) > 0");
                    table.ForeignKey(
                        name: "FK_AdoptionPlan_AdoptionMetric",
                        column: x => x.AdoptionMetricId,
                        principalSchema: "cm",
                        principalTable: "OutcomeMetric",
                        principalColumn: "OutcomeMetricId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdoptionPlan_CreatedByPerson",
                        column: x => x.CreatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdoptionPlan_DeletedByPerson",
                        column: x => x.DeletedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdoptionPlan_NarrativeVersion",
                        column: x => x.NarrativeVersionId,
                        principalSchema: "cm",
                        principalTable: "ChangeNarrativeVersion",
                        principalColumn: "ChangeNarrativeVersionId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdoptionPlan_ResponseOwnerPerson",
                        column: x => x.ResponseOwnerPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdoptionPlan_TargetBehavior",
                        column: x => x.TargetBehaviorId,
                        principalSchema: "cm",
                        principalTable: "TargetBehavior",
                        principalColumn: "TargetBehaviorId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdoptionPlan_UpdatedByPerson",
                        column: x => x.UpdatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ChangeCultureContext",
                schema: "cm",
                columns: table => new
                {
                    ChangeCultureContextId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NarrativeVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CulturePrincipleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Influence = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ChangeImpactSummary = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CorrelationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWID()"),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    DeletedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChangeCultureContext", x => x.ChangeCultureContextId);
                    table.CheckConstraint("CK_ChangeCultureContext_DeletedState", "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
                    table.CheckConstraint("CK_ChangeCultureContext_Influence", "[Influence] IN ('Enabler', 'Friction', 'Both')");
                    table.ForeignKey(
                        name: "FK_ChangeCultureContext_CreatedByPerson",
                        column: x => x.CreatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeCultureContext_CulturePrinciple",
                        column: x => x.CulturePrincipleId,
                        principalSchema: "dbo",
                        principalTable: "CulturePrinciple",
                        principalColumn: "CulturePrincipleId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeCultureContext_DeletedByPerson",
                        column: x => x.DeletedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeCultureContext_NarrativeVersion",
                        column: x => x.NarrativeVersionId,
                        principalSchema: "cm",
                        principalTable: "ChangeNarrativeVersion",
                        principalColumn: "ChangeNarrativeVersionId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeCultureContext_UpdatedByPerson",
                        column: x => x.UpdatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ChangeDecisionItem",
                schema: "cm",
                columns: table => new
                {
                    ChangeDecisionItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    ChangeDecisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemTypeCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    SourceStepCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    AssignedOwnerPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DueAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    ResolutionRequirementCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    StatusCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "OPEN"),
                    ResolvedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    ResolutionNotes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChangeDecisionItem", x => x.ChangeDecisionItemId);
                    table.CheckConstraint("CK_ChangeDecisionItem_ResolutionRequirement", "[ResolutionRequirementCode] IS NULL OR [ResolutionRequirementCode] IN ('BEFORE_ACTIVATION', 'BEFORE_MEASUREMENT', 'BY_DATE', 'BEFORE_NEXT_REVIEW')");
                    table.CheckConstraint("CK_ChangeDecisionItem_Status", "[StatusCode] IN ('OPEN', 'RESOLVED', 'WAIVED', 'CANCELED')");
                    table.CheckConstraint("CK_ChangeDecisionItem_Type", "[ItemTypeCode] IN ('CONDITION', 'REQUESTED_CHANGE')");
                    table.ForeignKey(
                        name: "FK_ChangeDecisionItem_AssignedOwnerPerson",
                        column: x => x.AssignedOwnerPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeDecisionItem_ChangeDecision",
                        column: x => x.ChangeDecisionId,
                        principalSchema: "cm",
                        principalTable: "ChangeDecision",
                        principalColumn: "ChangeDecisionId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MetricEvidencePlan",
                schema: "cm",
                columns: table => new
                {
                    MetricEvidencePlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NarrativeVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OutcomeMetricId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CollectionMethodCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CollectionMethodNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ExpectedEvidence = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ReadinessStatusCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false, defaultValue: "needs_setup"),
                    ReadinessNotes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CorrelationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWID()"),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    DeletedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MetricEvidencePlan", x => x.MetricEvidencePlanId);
                    table.CheckConstraint("CK_MetricEvidencePlan_CollectionMethodCode_NotEmpty", "LEN(TRIM([CollectionMethodCode])) > 0");
                    table.CheckConstraint("CK_MetricEvidencePlan_DeletedState", "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
                    table.CheckConstraint("CK_MetricEvidencePlan_ReadinessStatusCode_NotEmpty", "LEN(TRIM([ReadinessStatusCode])) > 0");
                    table.ForeignKey(
                        name: "FK_MetricEvidencePlan_CreatedByPerson",
                        column: x => x.CreatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MetricEvidencePlan_DeletedByPerson",
                        column: x => x.DeletedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MetricEvidencePlan_NarrativeVersion",
                        column: x => x.NarrativeVersionId,
                        principalSchema: "cm",
                        principalTable: "ChangeNarrativeVersion",
                        principalColumn: "ChangeNarrativeVersionId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MetricEvidencePlan_OutcomeMetric",
                        column: x => x.OutcomeMetricId,
                        principalSchema: "cm",
                        principalTable: "OutcomeMetric",
                        principalColumn: "OutcomeMetricId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MetricEvidencePlan_UpdatedByPerson",
                        column: x => x.UpdatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StructuredLearningSectionStepContentVersions",
                columns: table => new
                {
                    StructuredLearningSectionStepContentVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StructuredLearningSectionStepId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    Content = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    EditedByEmail = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Instruction = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StructuredLearningSectionStepContentVersions", x => x.StructuredLearningSectionStepContentVersionId);
                });

            migrationBuilder.CreateTable(
                name: "TechnologyApplication",
                schema: "dbo",
                columns: table => new
                {
                    TechnologyApplicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "Other"),
                    Vendor = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    IsInternal = table.Column<bool>(type: "bit", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OwnerPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Criticality = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Medium"),
                    IsSystemOfRecord = table.Column<bool>(type: "bit", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false, defaultValue: "Active"),
                    IntegrationNotes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ReplacementPlanNotes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastReviewedDate = table.Column<DateOnly>(type: "date", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyApplication", x => x.TechnologyApplicationId);
                    table.ForeignKey(
                        name: "FK_TechnologyApplication_Person_CreatedByPersonId",
                        column: x => x.CreatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId");
                    table.ForeignKey(
                        name: "FK_TechnologyApplication_Person_OwnerPersonId",
                        column: x => x.OwnerPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_TechnologyApplication_Tenant_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "dbo",
                        principalTable: "Tenant",
                        principalColumn: "TenantId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TechnologyCatalogTemplate",
                schema: "dbo",
                columns: table => new
                {
                    TechnologyCatalogTemplateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "Other"),
                    Vendor = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Industry = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsVerified = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyCatalogTemplate", x => x.TechnologyCatalogTemplateId);
                });

            migrationBuilder.CreateTable(
                name: "TechnologyApplicationDepartment",
                schema: "dbo",
                columns: table => new
                {
                    TechnologyApplicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DepartmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyApplicationDepartment", x => new { x.TechnologyApplicationId, x.DepartmentId });
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationDepartment_Department_DepartmentId",
                        column: x => x.DepartmentId,
                        principalSchema: "dbo",
                        principalTable: "Department",
                        principalColumn: "DepartmentId");
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationDepartment_TechnologyApplication_TechnologyApplicationId",
                        column: x => x.TechnologyApplicationId,
                        principalSchema: "dbo",
                        principalTable: "TechnologyApplication",
                        principalColumn: "TechnologyApplicationId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TechnologyApplicationJobRole",
                schema: "dbo",
                columns: table => new
                {
                    TechnologyApplicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    JobRoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyApplicationJobRole", x => new { x.TechnologyApplicationId, x.JobRoleId });
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationJobRole_JobRole_JobRoleId",
                        column: x => x.JobRoleId,
                        principalSchema: "dbo",
                        principalTable: "JobRole",
                        principalColumn: "JobRoleId");
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationJobRole_TechnologyApplication_TechnologyApplicationId",
                        column: x => x.TechnologyApplicationId,
                        principalSchema: "dbo",
                        principalTable: "TechnologyApplication",
                        principalColumn: "TechnologyApplicationId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TechnologyApplicationModule",
                schema: "dbo",
                columns: table => new
                {
                    TechnologyApplicationModuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TechnologyApplicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OwnerPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Criticality = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Medium"),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false, defaultValue: "Active"),
                    AdoptionStatus = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false, defaultValue: "InUse"),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyApplicationModule", x => x.TechnologyApplicationModuleId);
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationModule_Person_CreatedByPersonId",
                        column: x => x.CreatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId");
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationModule_Person_OwnerPersonId",
                        column: x => x.OwnerPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationModule_TechnologyApplication_TechnologyApplicationId",
                        column: x => x.TechnologyApplicationId,
                        principalSchema: "dbo",
                        principalTable: "TechnologyApplication",
                        principalColumn: "TechnologyApplicationId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TechnologyApplicationProcess",
                schema: "dbo",
                columns: table => new
                {
                    TechnologyApplicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProcessDocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyApplicationProcess", x => new { x.TechnologyApplicationId, x.ProcessDocumentId });
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationProcess_ProcessDocument_ProcessDocumentId",
                        column: x => x.ProcessDocumentId,
                        principalSchema: "dbo",
                        principalTable: "ProcessDocument",
                        principalColumn: "ProcessDocumentId");
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationProcess_TechnologyApplication_TechnologyApplicationId",
                        column: x => x.TechnologyApplicationId,
                        principalSchema: "dbo",
                        principalTable: "TechnologyApplication",
                        principalColumn: "TechnologyApplicationId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TechnologyApplicationSkill",
                schema: "dbo",
                columns: table => new
                {
                    TechnologyApplicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SkillId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyApplicationSkill", x => new { x.TechnologyApplicationId, x.SkillId });
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationSkill_Skill_SkillId",
                        column: x => x.SkillId,
                        principalSchema: "dbo",
                        principalTable: "Skill",
                        principalColumn: "SkillId");
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationSkill_TechnologyApplication_TechnologyApplicationId",
                        column: x => x.TechnologyApplicationId,
                        principalSchema: "dbo",
                        principalTable: "TechnologyApplication",
                        principalColumn: "TechnologyApplicationId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TechnologyCatalogTemplateModule",
                schema: "dbo",
                columns: table => new
                {
                    TechnologyCatalogTemplateModuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TechnologyCatalogTemplateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyCatalogTemplateModule", x => x.TechnologyCatalogTemplateModuleId);
                    table.ForeignKey(
                        name: "FK_TechnologyCatalogTemplateModule_TechnologyCatalogTemplate_TechnologyCatalogTemplateId",
                        column: x => x.TechnologyCatalogTemplateId,
                        principalSchema: "dbo",
                        principalTable: "TechnologyCatalogTemplate",
                        principalColumn: "TechnologyCatalogTemplateId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TechnologyApplicationModuleDepartment",
                schema: "dbo",
                columns: table => new
                {
                    TechnologyApplicationModuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DepartmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyApplicationModuleDepartment", x => new { x.TechnologyApplicationModuleId, x.DepartmentId });
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationModuleDepartment_Department_DepartmentId",
                        column: x => x.DepartmentId,
                        principalSchema: "dbo",
                        principalTable: "Department",
                        principalColumn: "DepartmentId");
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationModuleDepartment_TechnologyApplicationModule_TechnologyApplicationModuleId",
                        column: x => x.TechnologyApplicationModuleId,
                        principalSchema: "dbo",
                        principalTable: "TechnologyApplicationModule",
                        principalColumn: "TechnologyApplicationModuleId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TechnologyApplicationModuleJobRole",
                schema: "dbo",
                columns: table => new
                {
                    TechnologyApplicationModuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    JobRoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyApplicationModuleJobRole", x => new { x.TechnologyApplicationModuleId, x.JobRoleId });
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationModuleJobRole_JobRole_JobRoleId",
                        column: x => x.JobRoleId,
                        principalSchema: "dbo",
                        principalTable: "JobRole",
                        principalColumn: "JobRoleId");
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationModuleJobRole_TechnologyApplicationModule_TechnologyApplicationModuleId",
                        column: x => x.TechnologyApplicationModuleId,
                        principalSchema: "dbo",
                        principalTable: "TechnologyApplicationModule",
                        principalColumn: "TechnologyApplicationModuleId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TechnologyApplicationModuleProcess",
                schema: "dbo",
                columns: table => new
                {
                    TechnologyApplicationModuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProcessDocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyApplicationModuleProcess", x => new { x.TechnologyApplicationModuleId, x.ProcessDocumentId });
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationModuleProcess_ProcessDocument_ProcessDocumentId",
                        column: x => x.ProcessDocumentId,
                        principalSchema: "dbo",
                        principalTable: "ProcessDocument",
                        principalColumn: "ProcessDocumentId");
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationModuleProcess_TechnologyApplicationModule_TechnologyApplicationModuleId",
                        column: x => x.TechnologyApplicationModuleId,
                        principalSchema: "dbo",
                        principalTable: "TechnologyApplicationModule",
                        principalColumn: "TechnologyApplicationModuleId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TechnologyApplicationModuleSkill",
                schema: "dbo",
                columns: table => new
                {
                    TechnologyApplicationModuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SkillId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyApplicationModuleSkill", x => new { x.TechnologyApplicationModuleId, x.SkillId });
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationModuleSkill_Skill_SkillId",
                        column: x => x.SkillId,
                        principalSchema: "dbo",
                        principalTable: "Skill",
                        principalColumn: "SkillId");
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationModuleSkill_TechnologyApplicationModule_TechnologyApplicationModuleId",
                        column: x => x.TechnologyApplicationModuleId,
                        principalSchema: "dbo",
                        principalTable: "TechnologyApplicationModule",
                        principalColumn: "TechnologyApplicationModuleId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProcessDocument_AuthorPersonId",
                schema: "dbo",
                table: "ProcessDocument",
                column: "AuthorPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ProcessDocument_CreatedByPersonId",
                schema: "dbo",
                table: "ProcessDocument",
                column: "CreatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_OutcomeMetric_MetricOwnerPersonId",
                schema: "cm",
                table: "OutcomeMetric",
                column: "MetricOwnerPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_OutcomeMetric_ValidationOwnerPersonId",
                schema: "cm",
                table: "OutcomeMetric",
                column: "ValidationOwnerPersonId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_OutcomeMetric_AdoptionDimensionCode_Allowed",
                schema: "cm",
                table: "OutcomeMetric",
                sql: "[AdoptionDimensionCode] IS NULL OR [AdoptionDimensionCode] IN ('SPEED', 'UTILIZATION', 'PROFICIENCY')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_OutcomeMetric_ApprovalStatusCode_Allowed",
                schema: "cm",
                table: "OutcomeMetric",
                sql: "[ApprovalStatusCode] IN ('DRAFT', 'APPROVED')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_OutcomeMetric_CategoryCode_Allowed",
                schema: "cm",
                table: "OutcomeMetric",
                sql: "[CategoryCode] IN ('BUSINESS', 'ADOPTION')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CulturePrincipleBehavior_BehaviorType",
                schema: "dbo",
                table: "CulturePrincipleBehavior",
                sql: "[BehaviorType] IN ('ExpectedBehavior', 'BehaviorToAvoid', 'LeadershipExpectation', 'EmployeeExpectation', 'AITransformationImplication', 'LeadershipBehavior', 'AIImplication')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ChangeDecision_Conditions_RequiredForConditionalApprove",
                schema: "cm",
                table: "ChangeDecision",
                sql: "[IsDraft] = 1 OR [DecisionTypeId] <> 2 OR ([Conditions] IS NOT NULL AND LEN(TRIM([Conditions])) > 0)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ChangeDecision_DecisionReason_NotEmpty",
                schema: "cm",
                table: "ChangeDecision",
                sql: "[IsDraft] = 1 OR ([DecisionReason] IS NOT NULL AND LEN(TRIM([DecisionReason])) > 0)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ChangeDecision_DecisionType_RequiredWhenRecorded",
                schema: "cm",
                table: "ChangeDecision",
                sql: "[IsDraft] = 1 OR [DecisionTypeId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AdoptionPlan_AdoptionMetricId",
                schema: "cm",
                table: "AdoptionPlan",
                column: "AdoptionMetricId");

            migrationBuilder.CreateIndex(
                name: "IX_AdoptionPlan_CreatedByPersonId",
                schema: "cm",
                table: "AdoptionPlan",
                column: "CreatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_AdoptionPlan_DeletedByPersonId",
                schema: "cm",
                table: "AdoptionPlan",
                column: "DeletedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_AdoptionPlan_NarrativeVersionId",
                schema: "cm",
                table: "AdoptionPlan",
                column: "NarrativeVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_AdoptionPlan_ResponseOwnerPersonId",
                schema: "cm",
                table: "AdoptionPlan",
                column: "ResponseOwnerPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_AdoptionPlan_TenantId",
                schema: "cm",
                table: "AdoptionPlan",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_AdoptionPlan_UpdatedByPersonId",
                schema: "cm",
                table: "AdoptionPlan",
                column: "UpdatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "UX_AdoptionPlan_TargetBehaviorId",
                schema: "cm",
                table: "AdoptionPlan",
                column: "TargetBehaviorId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChangeCultureContext_CreatedByPersonId",
                schema: "cm",
                table: "ChangeCultureContext",
                column: "CreatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeCultureContext_CulturePrincipleId",
                schema: "cm",
                table: "ChangeCultureContext",
                column: "CulturePrincipleId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeCultureContext_DeletedByPersonId",
                schema: "cm",
                table: "ChangeCultureContext",
                column: "DeletedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeCultureContext_TenantId",
                schema: "cm",
                table: "ChangeCultureContext",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeCultureContext_UpdatedByPersonId",
                schema: "cm",
                table: "ChangeCultureContext",
                column: "UpdatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "UX_ChangeCultureContext_NarrativeVersion_CulturePrinciple",
                schema: "cm",
                table: "ChangeCultureContext",
                columns: new[] { "NarrativeVersionId", "CulturePrincipleId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChangeDecisionItem_AssignedOwnerPersonId",
                schema: "cm",
                table: "ChangeDecisionItem",
                column: "AssignedOwnerPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeDecisionItem_ChangeDecisionId",
                schema: "cm",
                table: "ChangeDecisionItem",
                column: "ChangeDecisionId");

            migrationBuilder.CreateIndex(
                name: "IX_MetricEvidencePlan_CreatedByPersonId",
                schema: "cm",
                table: "MetricEvidencePlan",
                column: "CreatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_MetricEvidencePlan_DeletedByPersonId",
                schema: "cm",
                table: "MetricEvidencePlan",
                column: "DeletedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_MetricEvidencePlan_NarrativeVersionId",
                schema: "cm",
                table: "MetricEvidencePlan",
                column: "NarrativeVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_MetricEvidencePlan_TenantId",
                schema: "cm",
                table: "MetricEvidencePlan",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_MetricEvidencePlan_UpdatedByPersonId",
                schema: "cm",
                table: "MetricEvidencePlan",
                column: "UpdatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "UX_MetricEvidencePlan_OutcomeMetricId",
                schema: "cm",
                table: "MetricEvidencePlan",
                column: "OutcomeMetricId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyApplication_CreatedByPersonId",
                schema: "dbo",
                table: "TechnologyApplication",
                column: "CreatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyApplication_OwnerPersonId",
                schema: "dbo",
                table: "TechnologyApplication",
                column: "OwnerPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyApplication_TenantId",
                schema: "dbo",
                table: "TechnologyApplication",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyApplicationDepartment_DepartmentId",
                schema: "dbo",
                table: "TechnologyApplicationDepartment",
                column: "DepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyApplicationJobRole_JobRoleId",
                schema: "dbo",
                table: "TechnologyApplicationJobRole",
                column: "JobRoleId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyApplicationModule_CreatedByPersonId",
                schema: "dbo",
                table: "TechnologyApplicationModule",
                column: "CreatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyApplicationModule_OwnerPersonId",
                schema: "dbo",
                table: "TechnologyApplicationModule",
                column: "OwnerPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyApplicationModule_TechnologyApplicationId",
                schema: "dbo",
                table: "TechnologyApplicationModule",
                column: "TechnologyApplicationId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyApplicationModuleDepartment_DepartmentId",
                schema: "dbo",
                table: "TechnologyApplicationModuleDepartment",
                column: "DepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyApplicationModuleJobRole_JobRoleId",
                schema: "dbo",
                table: "TechnologyApplicationModuleJobRole",
                column: "JobRoleId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyApplicationModuleProcess_ProcessDocumentId",
                schema: "dbo",
                table: "TechnologyApplicationModuleProcess",
                column: "ProcessDocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyApplicationModuleSkill_SkillId",
                schema: "dbo",
                table: "TechnologyApplicationModuleSkill",
                column: "SkillId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyApplicationProcess_ProcessDocumentId",
                schema: "dbo",
                table: "TechnologyApplicationProcess",
                column: "ProcessDocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyApplicationSkill_SkillId",
                schema: "dbo",
                table: "TechnologyApplicationSkill",
                column: "SkillId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyCatalogTemplate_Name",
                schema: "dbo",
                table: "TechnologyCatalogTemplate",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyCatalogTemplateModule_TechnologyCatalogTemplateId",
                schema: "dbo",
                table: "TechnologyCatalogTemplateModule",
                column: "TechnologyCatalogTemplateId");

            migrationBuilder.AddForeignKey(
                name: "FK_OutcomeMetric_MetricOwnerPerson",
                schema: "cm",
                table: "OutcomeMetric",
                column: "MetricOwnerPersonId",
                principalSchema: "dbo",
                principalTable: "Person",
                principalColumn: "PersonId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_OutcomeMetric_ValidationOwnerPerson",
                schema: "cm",
                table: "OutcomeMetric",
                column: "ValidationOwnerPersonId",
                principalSchema: "dbo",
                principalTable: "Person",
                principalColumn: "PersonId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProcessDocument_Person_AuthorPersonId",
                schema: "dbo",
                table: "ProcessDocument",
                column: "AuthorPersonId",
                principalSchema: "dbo",
                principalTable: "Person",
                principalColumn: "PersonId");

            migrationBuilder.AddForeignKey(
                name: "FK_ProcessDocument_Person_CreatedByPersonId",
                schema: "dbo",
                table: "ProcessDocument",
                column: "CreatedByPersonId",
                principalSchema: "dbo",
                principalTable: "Person",
                principalColumn: "PersonId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_OutcomeMetric_MetricOwnerPerson",
                schema: "cm",
                table: "OutcomeMetric");

            migrationBuilder.DropForeignKey(
                name: "FK_OutcomeMetric_ValidationOwnerPerson",
                schema: "cm",
                table: "OutcomeMetric");

            migrationBuilder.DropForeignKey(
                name: "FK_ProcessDocument_Person_AuthorPersonId",
                schema: "dbo",
                table: "ProcessDocument");

            migrationBuilder.DropForeignKey(
                name: "FK_ProcessDocument_Person_CreatedByPersonId",
                schema: "dbo",
                table: "ProcessDocument");

            migrationBuilder.DropTable(
                name: "AdoptionPlan",
                schema: "cm");

            migrationBuilder.DropTable(
                name: "ChangeCultureContext",
                schema: "cm");

            migrationBuilder.DropTable(
                name: "ChangeDecisionItem",
                schema: "cm");

            migrationBuilder.DropTable(
                name: "MetricEvidencePlan",
                schema: "cm");

            migrationBuilder.DropTable(
                name: "StructuredLearningSectionStepContentVersions");

            migrationBuilder.DropTable(
                name: "TechnologyApplicationDepartment",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "TechnologyApplicationJobRole",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "TechnologyApplicationModuleDepartment",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "TechnologyApplicationModuleJobRole",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "TechnologyApplicationModuleProcess",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "TechnologyApplicationModuleSkill",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "TechnologyApplicationProcess",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "TechnologyApplicationSkill",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "TechnologyCatalogTemplateModule",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "TechnologyApplicationModule",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "TechnologyCatalogTemplate",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "TechnologyApplication",
                schema: "dbo");

            migrationBuilder.DropIndex(
                name: "IX_ProcessDocument_AuthorPersonId",
                schema: "dbo",
                table: "ProcessDocument");

            migrationBuilder.DropIndex(
                name: "IX_ProcessDocument_CreatedByPersonId",
                schema: "dbo",
                table: "ProcessDocument");

            migrationBuilder.DropIndex(
                name: "IX_OutcomeMetric_MetricOwnerPersonId",
                schema: "cm",
                table: "OutcomeMetric");

            migrationBuilder.DropIndex(
                name: "IX_OutcomeMetric_ValidationOwnerPersonId",
                schema: "cm",
                table: "OutcomeMetric");

            migrationBuilder.DropCheckConstraint(
                name: "CK_OutcomeMetric_AdoptionDimensionCode_Allowed",
                schema: "cm",
                table: "OutcomeMetric");

            migrationBuilder.DropCheckConstraint(
                name: "CK_OutcomeMetric_ApprovalStatusCode_Allowed",
                schema: "cm",
                table: "OutcomeMetric");

            migrationBuilder.DropCheckConstraint(
                name: "CK_OutcomeMetric_CategoryCode_Allowed",
                schema: "cm",
                table: "OutcomeMetric");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CulturePrincipleBehavior_BehaviorType",
                schema: "dbo",
                table: "CulturePrincipleBehavior");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ChangeDecision_Conditions_RequiredForConditionalApprove",
                schema: "cm",
                table: "ChangeDecision");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ChangeDecision_DecisionReason_NotEmpty",
                schema: "cm",
                table: "ChangeDecision");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ChangeDecision_DecisionType_RequiredWhenRecorded",
                schema: "cm",
                table: "ChangeDecision");

            migrationBuilder.DropColumn(
                name: "EditedByEmail",
                table: "StructuredLearningSectionTextVersions");

            migrationBuilder.DropColumn(
                name: "EditedByEmail",
                schema: "dbo",
                table: "StructuredLearningIllustration");

            migrationBuilder.DropColumn(
                name: "SourceDocumentFileName",
                schema: "dbo",
                table: "StructuredLearningDocument");

            migrationBuilder.DropColumn(
                name: "SourceDocumentStoragePath",
                schema: "dbo",
                table: "StructuredLearningDocument");

            migrationBuilder.DropColumn(
                name: "AuthorPersonId",
                schema: "dbo",
                table: "ProcessDocument");

            migrationBuilder.DropColumn(
                name: "CreatedByPersonId",
                schema: "dbo",
                table: "ProcessDocument");

            migrationBuilder.DropColumn(
                name: "DocumentType",
                schema: "dbo",
                table: "ProcessDocument");

            migrationBuilder.DropColumn(
                name: "AdoptionDimensionCode",
                schema: "cm",
                table: "OutcomeMetric");

            migrationBuilder.DropColumn(
                name: "ApprovalStatusCode",
                schema: "cm",
                table: "OutcomeMetric");

            migrationBuilder.DropColumn(
                name: "CategoryCode",
                schema: "cm",
                table: "OutcomeMetric");

            migrationBuilder.DropColumn(
                name: "GuardrailMaxValue",
                schema: "cm",
                table: "OutcomeMetric");

            migrationBuilder.DropColumn(
                name: "GuardrailMinValue",
                schema: "cm",
                table: "OutcomeMetric");

            migrationBuilder.DropColumn(
                name: "MeasurementTiming",
                schema: "cm",
                table: "OutcomeMetric");

            migrationBuilder.DropColumn(
                name: "MetricOwnerPersonId",
                schema: "cm",
                table: "OutcomeMetric");

            migrationBuilder.DropColumn(
                name: "ValidationOwnerPersonId",
                schema: "cm",
                table: "OutcomeMetric");

            migrationBuilder.DropColumn(
                name: "IsDraft",
                schema: "cm",
                table: "ChangeDecision");

            migrationBuilder.DropColumn(
                name: "ReadinessStatusAtDecisionCode",
                schema: "cm",
                table: "ChangeDecision");

            migrationBuilder.DropColumn(
                name: "ResubmissionAllowed",
                schema: "cm",
                table: "ChangeDecision");

            migrationBuilder.AlterColumn<short>(
                name: "DecisionTypeId",
                schema: "cm",
                table: "ChangeDecision",
                type: "smallint",
                nullable: false,
                defaultValue: (short)0,
                oldClrType: typeof(short),
                oldType: "smallint",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "DecisionReason",
                schema: "cm",
                table: "ChangeDecision",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(2000)",
                oldMaxLength: 2000,
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_CulturePrincipleBehavior_BehaviorType",
                schema: "dbo",
                table: "CulturePrincipleBehavior",
                sql: "[BehaviorType] IN ('ExpectedBehavior', 'BehaviorToAvoid', 'LeadershipExpectation', 'EmployeeExpectation', 'AITransformationImplication')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ChangeDecision_Conditions_RequiredForConditionalApprove",
                schema: "cm",
                table: "ChangeDecision",
                sql: "[DecisionTypeId] <> 2 OR ([Conditions] IS NOT NULL AND LEN(TRIM([Conditions])) > 0)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ChangeDecision_DecisionReason_NotEmpty",
                schema: "cm",
                table: "ChangeDecision",
                sql: "LEN(TRIM([DecisionReason])) > 0");
        }
    }
}
