using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddTransformationInitiativeFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "ref");

            migrationBuilder.CreateTable(
                name: "PriorityType",
                schema: "ref",
                columns: table => new
                {
                    TypeId = table.Column<short>(type: "smallint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SortOrder = table.Column<short>(type: "smallint", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PriorityType", x => x.TypeId);
                    table.CheckConstraint("CK_PriorityType_Code_NotEmpty", "LEN(TRIM([Code])) > 0");
                    table.CheckConstraint("CK_PriorityType_SortOrder_Positive", "[SortOrder] > 0");
                });

            migrationBuilder.CreateTable(
                name: "SourceSystemType",
                schema: "ref",
                columns: table => new
                {
                    TypeId = table.Column<short>(type: "smallint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsExternal = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<short>(type: "smallint", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SourceSystemType", x => x.TypeId);
                    table.CheckConstraint("CK_SourceSystemType_Code_NotEmpty", "LEN(TRIM([Code])) > 0");
                    table.CheckConstraint("CK_SourceSystemType_SortOrder_Positive", "[SortOrder] > 0");
                });

            migrationBuilder.CreateTable(
                name: "TransformationLifecycleStageType",
                schema: "ref",
                columns: table => new
                {
                    TypeId = table.Column<short>(type: "smallint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SortOrder = table.Column<short>(type: "smallint", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TransformationLifecycleStageType", x => x.TypeId);
                    table.CheckConstraint("CK_TransformationLifecycleStageType_Code_NotEmpty", "LEN(TRIM([Code])) > 0");
                    table.CheckConstraint("CK_TransformationLifecycleStageType_SortOrder_Positive", "[SortOrder] > 0");
                });

            migrationBuilder.CreateTable(
                name: "TransformationStatusType",
                schema: "ref",
                columns: table => new
                {
                    TypeId = table.Column<short>(type: "smallint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SortOrder = table.Column<short>(type: "smallint", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TransformationStatusType", x => x.TypeId);
                    table.CheckConstraint("CK_TransformationStatusType_Code_NotEmpty", "LEN(TRIM([Code])) > 0");
                    table.CheckConstraint("CK_TransformationStatusType_SortOrder_Positive", "[SortOrder] > 0");
                });

            migrationBuilder.CreateTable(
                name: "TransformationInitiative",
                schema: "dbo",
                columns: table => new
                {
                    InitiativeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InitiativeNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    InitiativeName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Summary = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    StatusTypeId = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)1),
                    LifecycleStageTypeId = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)1),
                    PriorityTypeId = table.Column<short>(type: "smallint", nullable: true),
                    SponsorPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TransformationLeadPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RequestingDepartmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ProposedStartDate = table.Column<DateOnly>(type: "date", nullable: true),
                    TargetEffectiveDate = table.Column<DateOnly>(type: "date", nullable: true),
                    BenefitRealizationDate = table.Column<DateOnly>(type: "date", nullable: true),
                    SourceSystemTypeId = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)1),
                    SourceRecordKey = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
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
                    table.PrimaryKey("PK_TransformationInitiative", x => x.InitiativeId);
                    table.CheckConstraint("CK_TransformationInitiative_DateOrder", "([TargetEffectiveDate] IS NULL OR [ProposedStartDate] IS NULL OR [TargetEffectiveDate] >= [ProposedStartDate]) AND ([BenefitRealizationDate] IS NULL OR [TargetEffectiveDate] IS NULL OR [BenefitRealizationDate] >= [TargetEffectiveDate])");
                    table.CheckConstraint("CK_TransformationInitiative_DeletedState", "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
                    table.CheckConstraint("CK_TransformationInitiative_InitiativeName_Length", "LEN(TRIM([InitiativeName])) >= 5");
                    table.CheckConstraint("CK_TransformationInitiative_InitiativeNumber_NotEmpty", "LEN(TRIM([InitiativeNumber])) > 0");
                    table.ForeignKey(
                        name: "FK_TransformationInitiative_CreatedByPerson",
                        column: x => x.CreatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TransformationInitiative_DeletedByPerson",
                        column: x => x.DeletedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TransformationInitiative_LifecycleStageType",
                        column: x => x.LifecycleStageTypeId,
                        principalSchema: "ref",
                        principalTable: "TransformationLifecycleStageType",
                        principalColumn: "TypeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TransformationInitiative_PriorityType",
                        column: x => x.PriorityTypeId,
                        principalSchema: "ref",
                        principalTable: "PriorityType",
                        principalColumn: "TypeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TransformationInitiative_RequestingDepartment",
                        column: x => x.RequestingDepartmentId,
                        principalSchema: "dbo",
                        principalTable: "Department",
                        principalColumn: "DepartmentId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TransformationInitiative_SourceSystemType",
                        column: x => x.SourceSystemTypeId,
                        principalSchema: "ref",
                        principalTable: "SourceSystemType",
                        principalColumn: "TypeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TransformationInitiative_SponsorPerson",
                        column: x => x.SponsorPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TransformationInitiative_StatusType",
                        column: x => x.StatusTypeId,
                        principalSchema: "ref",
                        principalTable: "TransformationStatusType",
                        principalColumn: "TypeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TransformationInitiative_Tenant",
                        column: x => x.TenantId,
                        principalSchema: "dbo",
                        principalTable: "Tenant",
                        principalColumn: "TenantId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TransformationInitiative_TransformationLeadPerson",
                        column: x => x.TransformationLeadPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TransformationInitiative_UpdatedByPerson",
                        column: x => x.UpdatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "ref",
                table: "PriorityType",
                columns: new[] { "TypeId", "Code", "CreatedAtUtc", "Description", "IsActive", "IsSystem", "Name", "SortOrder" },
                values: new object[,]
                {
                    { (short)1, "LOW", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), null, true, true, "Low", (short)1 },
                    { (short)2, "MEDIUM", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), null, true, true, "Medium", (short)2 },
                    { (short)3, "HIGH", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), null, true, true, "High", (short)3 },
                    { (short)4, "CRITICAL", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), null, true, true, "Critical", (short)4 }
                });

            migrationBuilder.InsertData(
                schema: "ref",
                table: "SourceSystemType",
                columns: new[] { "TypeId", "Code", "CreatedAtUtc", "Description", "IsActive", "IsExternal", "IsSystem", "Name", "SortOrder" },
                values: new object[,]
                {
                    { (short)1, "ENGRAMSIQ", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), null, true, false, true, "EngramsIQ", (short)1 },
                    { (short)2, "AZURE_DEVOPS", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), null, true, true, true, "Azure DevOps", (short)2 },
                    { (short)3, "JIRA", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), null, true, true, true, "Jira", (short)3 },
                    { (short)4, "SERVICENOW", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), null, true, true, true, "ServiceNow", (short)4 },
                    { (short)5, "IMPORTED", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), null, true, true, true, "Imported File", (short)5 },
                    { (short)6, "OTHER", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), null, true, true, true, "Other", (short)6 }
                });

            migrationBuilder.InsertData(
                schema: "ref",
                table: "TransformationLifecycleStageType",
                columns: new[] { "TypeId", "Code", "CreatedAtUtc", "Description", "IsActive", "IsSystem", "Name", "SortOrder" },
                values: new object[,]
                {
                    { (short)1, "INITIATE", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), null, true, true, "Initiate", (short)1 },
                    { (short)2, "DESIGN", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), null, true, true, "Design", (short)2 },
                    { (short)3, "DEVELOP", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), null, true, true, "Develop", (short)3 },
                    { (short)4, "DEPLOY", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), null, true, true, "Deploy", (short)4 },
                    { (short)5, "GO_LIVE", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), null, true, true, "Go-Live", (short)5 },
                    { (short)6, "STABILIZE", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), null, true, true, "Stabilize", (short)6 },
                    { (short)7, "BENEFIT_REALIZED", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), null, true, true, "Benefit Realized", (short)7 }
                });

            migrationBuilder.InsertData(
                schema: "ref",
                table: "TransformationStatusType",
                columns: new[] { "TypeId", "Code", "CreatedAtUtc", "Description", "IsActive", "IsSystem", "Name", "SortOrder" },
                values: new object[,]
                {
                    { (short)1, "DRAFT", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Cambio en preparación.", true, true, "Draft", (short)1 },
                    { (short)2, "SPONSORSHIP_REVIEW", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Esperando decisión del sponsor.", true, true, "Sponsorship Review", (short)2 },
                    { (short)3, "DISCOVERY_AUTHORIZED", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Aprobado para Discovery.", true, true, "Discovery Authorized", (short)3 },
                    { (short)4, "ACTIVE", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Transformación activa.", true, true, "Active", (short)4 },
                    { (short)5, "ON_HOLD", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Temporalmente detenida.", true, true, "On Hold", (short)5 },
                    { (short)6, "CLOSED", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Terminada y cerrada.", true, true, "Closed", (short)6 },
                    { (short)7, "CANCELLED", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Cancelada antes de concluir.", true, true, "Cancelled", (short)7 }
                });

            migrationBuilder.CreateIndex(
                name: "UX_PriorityType_Code",
                schema: "ref",
                table: "PriorityType",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_SourceSystemType_Code",
                schema: "ref",
                table: "SourceSystemType",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TransformationInitiative_CreatedByPersonId",
                schema: "dbo",
                table: "TransformationInitiative",
                column: "CreatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_TransformationInitiative_DeletedByPersonId",
                schema: "dbo",
                table: "TransformationInitiative",
                column: "DeletedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_TransformationInitiative_LifecycleStageTypeId",
                schema: "dbo",
                table: "TransformationInitiative",
                column: "LifecycleStageTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_TransformationInitiative_PriorityTypeId",
                schema: "dbo",
                table: "TransformationInitiative",
                column: "PriorityTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_TransformationInitiative_RequestingDepartmentId",
                schema: "dbo",
                table: "TransformationInitiative",
                column: "RequestingDepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_TransformationInitiative_SourceSystemTypeId",
                schema: "dbo",
                table: "TransformationInitiative",
                column: "SourceSystemTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_TransformationInitiative_SponsorPersonId",
                schema: "dbo",
                table: "TransformationInitiative",
                column: "SponsorPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_TransformationInitiative_StatusTypeId",
                schema: "dbo",
                table: "TransformationInitiative",
                column: "StatusTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_TransformationInitiative_TenantId",
                schema: "dbo",
                table: "TransformationInitiative",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_TransformationInitiative_TransformationLeadPersonId",
                schema: "dbo",
                table: "TransformationInitiative",
                column: "TransformationLeadPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_TransformationInitiative_UpdatedByPersonId",
                schema: "dbo",
                table: "TransformationInitiative",
                column: "UpdatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "UX_TransformationInitiative_Tenant_InitiativeNumber",
                schema: "dbo",
                table: "TransformationInitiative",
                columns: new[] { "TenantId", "InitiativeNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_TransformationLifecycleStageType_Code",
                schema: "ref",
                table: "TransformationLifecycleStageType",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_TransformationStatusType_Code",
                schema: "ref",
                table: "TransformationStatusType",
                column: "Code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TransformationInitiative",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "TransformationLifecycleStageType",
                schema: "ref");

            migrationBuilder.DropTable(
                name: "PriorityType",
                schema: "ref");

            migrationBuilder.DropTable(
                name: "SourceSystemType",
                schema: "ref");

            migrationBuilder.DropTable(
                name: "TransformationStatusType",
                schema: "ref");
        }
    }
}
