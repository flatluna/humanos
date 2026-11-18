using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddChangeNarrativeFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ChangeNarrativeStatusType",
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
                    table.PrimaryKey("PK_ChangeNarrativeStatusType", x => x.TypeId);
                    table.CheckConstraint("CK_ChangeNarrativeStatusType_Code_NotEmpty", "LEN(TRIM([Code])) > 0");
                    table.CheckConstraint("CK_ChangeNarrativeStatusType_SortOrder_Positive", "[SortOrder] > 0");
                });

            migrationBuilder.CreateTable(
                name: "InformationConfidenceType",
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
                    table.PrimaryKey("PK_InformationConfidenceType", x => x.TypeId);
                    table.CheckConstraint("CK_InformationConfidenceType_Code_NotEmpty", "LEN(TRIM([Code])) > 0");
                    table.CheckConstraint("CK_InformationConfidenceType_SortOrder_Positive", "[SortOrder] > 0");
                });

            migrationBuilder.CreateTable(
                name: "ChangeNarrative",
                schema: "cm",
                columns: table => new
                {
                    ChangeNarrativeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InitiativeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NarrativeNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    NarrativeName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CurrentDraftVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CurrentApprovedVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OwnerPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessOwnerPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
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
                    table.PrimaryKey("PK_ChangeNarrative", x => x.ChangeNarrativeId);
                    table.CheckConstraint("CK_ChangeNarrative_DeletedState", "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
                    table.CheckConstraint("CK_ChangeNarrative_NarrativeName_Length", "LEN(TRIM([NarrativeName])) >= 5");
                    table.CheckConstraint("CK_ChangeNarrative_NarrativeNumber_NotEmpty", "LEN(TRIM([NarrativeNumber])) > 0");
                    table.ForeignKey(
                        name: "FK_ChangeNarrative_BusinessOwnerPerson",
                        column: x => x.BusinessOwnerPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeNarrative_CreatedByPerson",
                        column: x => x.CreatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeNarrative_DeletedByPerson",
                        column: x => x.DeletedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeNarrative_Initiative",
                        column: x => x.InitiativeId,
                        principalSchema: "cm",
                        principalTable: "TransformationInitiative",
                        principalColumn: "InitiativeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeNarrative_OwnerPerson",
                        column: x => x.OwnerPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeNarrative_Tenant",
                        column: x => x.TenantId,
                        principalSchema: "dbo",
                        principalTable: "Tenant",
                        principalColumn: "TenantId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeNarrative_UpdatedByPerson",
                        column: x => x.UpdatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ChangeNarrativeVersion",
                schema: "cm",
                columns: table => new
                {
                    ChangeNarrativeVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChangeNarrativeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    StatusTypeId = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)1),
                    ChangeStatement = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    NotChangingStatement = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    WhyNow = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    ProblemOpportunity = table.Column<string>(type: "nvarchar(3000)", maxLength: 3000, nullable: false),
                    AudienceMessage = table.Column<string>(type: "nvarchar(3000)", maxLength: 3000, nullable: true),
                    ScopeSummary = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    TargetBehaviorSummary = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    OutcomeSummary = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Assumptions = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Constraints = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    InformationConfidenceTypeId = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)1),
                    SubmittedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    SubmittedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    ApprovedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SupersedesVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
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
                    table.PrimaryKey("PK_ChangeNarrativeVersion", x => x.ChangeNarrativeVersionId);
                    table.CheckConstraint("CK_ChangeNarrativeVersion_Assumptions_Json", "[Assumptions] IS NULL OR ISJSON([Assumptions]) = 1 OR LEN(TRIM([Assumptions])) > 0");
                    table.CheckConstraint("CK_ChangeNarrativeVersion_ChangeStatement_Length", "LEN(TRIM([ChangeStatement])) >= 20");
                    table.CheckConstraint("CK_ChangeNarrativeVersion_Constraints_Json", "[Constraints] IS NULL OR ISJSON([Constraints]) = 1 OR LEN(TRIM([Constraints])) > 0");
                    table.CheckConstraint("CK_ChangeNarrativeVersion_DeletedState", "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
                    table.CheckConstraint("CK_ChangeNarrativeVersion_ProblemOpportunity_NotEmpty", "LEN(TRIM([ProblemOpportunity])) > 0");
                    table.CheckConstraint("CK_ChangeNarrativeVersion_VersionNumber_Positive", "[VersionNumber] > 0");
                    table.CheckConstraint("CK_ChangeNarrativeVersion_WhyNow_Length", "LEN(TRIM([WhyNow])) >= 20");
                    table.ForeignKey(
                        name: "FK_ChangeNarrativeVersion_ApprovedByPerson",
                        column: x => x.ApprovedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeNarrativeVersion_ChangeNarrative",
                        column: x => x.ChangeNarrativeId,
                        principalSchema: "cm",
                        principalTable: "ChangeNarrative",
                        principalColumn: "ChangeNarrativeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeNarrativeVersion_CreatedByPerson",
                        column: x => x.CreatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeNarrativeVersion_DeletedByPerson",
                        column: x => x.DeletedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeNarrativeVersion_InformationConfidenceType",
                        column: x => x.InformationConfidenceTypeId,
                        principalSchema: "ref",
                        principalTable: "InformationConfidenceType",
                        principalColumn: "TypeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeNarrativeVersion_StatusType",
                        column: x => x.StatusTypeId,
                        principalSchema: "ref",
                        principalTable: "ChangeNarrativeStatusType",
                        principalColumn: "TypeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeNarrativeVersion_SubmittedByPerson",
                        column: x => x.SubmittedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeNarrativeVersion_SupersedesVersion",
                        column: x => x.SupersedesVersionId,
                        principalSchema: "cm",
                        principalTable: "ChangeNarrativeVersion",
                        principalColumn: "ChangeNarrativeVersionId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeNarrativeVersion_UpdatedByPerson",
                        column: x => x.UpdatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "ref",
                table: "ChangeNarrativeStatusType",
                columns: new[] { "TypeId", "Code", "CreatedAtUtc", "Description", "IsActive", "IsSystem", "Name", "SortOrder" },
                values: new object[,]
                {
                    { (short)1, "DRAFT", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Narrative version being edited.", true, true, "Draft", (short)1 },
                    { (short)2, "IN_REVIEW", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Submitted and awaiting sponsor/reviewer decision.", true, true, "In Review", (short)2 },
                    { (short)3, "APPROVED", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Approved and immutable.", true, true, "Approved", (short)3 },
                    { (short)4, "REJECTED", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Returned for rework after review.", true, true, "Rejected", (short)4 },
                    { (short)5, "SUPERSEDED", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Replaced by a later approved version.", true, true, "Superseded", (short)5 }
                });

            migrationBuilder.InsertData(
                schema: "ref",
                table: "InformationConfidenceType",
                columns: new[] { "TypeId", "Code", "CreatedAtUtc", "Description", "IsActive", "IsSystem", "Name", "SortOrder" },
                values: new object[,]
                {
                    { (short)1, "PRELIMINARY", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Early, unverified information.", true, true, "Preliminary", (short)1 },
                    { (short)2, "VALIDATED", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Cross-checked against at least one evidence source.", true, true, "Validated", (short)2 },
                    { (short)3, "CONFIRMED", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Confirmed by sponsor/stakeholder sign-off.", true, true, "Confirmed", (short)3 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_ChangeNarrative_BusinessOwnerPersonId",
                schema: "cm",
                table: "ChangeNarrative",
                column: "BusinessOwnerPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeNarrative_CreatedByPersonId",
                schema: "cm",
                table: "ChangeNarrative",
                column: "CreatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeNarrative_CurrentApprovedVersionId",
                schema: "cm",
                table: "ChangeNarrative",
                column: "CurrentApprovedVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeNarrative_CurrentDraftVersionId",
                schema: "cm",
                table: "ChangeNarrative",
                column: "CurrentDraftVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeNarrative_DeletedByPersonId",
                schema: "cm",
                table: "ChangeNarrative",
                column: "DeletedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeNarrative_InitiativeId",
                schema: "cm",
                table: "ChangeNarrative",
                column: "InitiativeId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeNarrative_OwnerPersonId",
                schema: "cm",
                table: "ChangeNarrative",
                column: "OwnerPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeNarrative_TenantId",
                schema: "cm",
                table: "ChangeNarrative",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeNarrative_UpdatedByPersonId",
                schema: "cm",
                table: "ChangeNarrative",
                column: "UpdatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "UX_ChangeNarrative_Tenant_Initiative",
                schema: "cm",
                table: "ChangeNarrative",
                columns: new[] { "TenantId", "InitiativeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_ChangeNarrative_Tenant_NarrativeNumber",
                schema: "cm",
                table: "ChangeNarrative",
                columns: new[] { "TenantId", "NarrativeNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_ChangeNarrativeStatusType_Code",
                schema: "ref",
                table: "ChangeNarrativeStatusType",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChangeNarrativeVersion_ApprovedByPersonId",
                schema: "cm",
                table: "ChangeNarrativeVersion",
                column: "ApprovedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeNarrativeVersion_CreatedByPersonId",
                schema: "cm",
                table: "ChangeNarrativeVersion",
                column: "CreatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeNarrativeVersion_DeletedByPersonId",
                schema: "cm",
                table: "ChangeNarrativeVersion",
                column: "DeletedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeNarrativeVersion_InformationConfidenceTypeId",
                schema: "cm",
                table: "ChangeNarrativeVersion",
                column: "InformationConfidenceTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeNarrativeVersion_StatusTypeId",
                schema: "cm",
                table: "ChangeNarrativeVersion",
                column: "StatusTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeNarrativeVersion_SubmittedByPersonId",
                schema: "cm",
                table: "ChangeNarrativeVersion",
                column: "SubmittedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeNarrativeVersion_SupersedesVersionId",
                schema: "cm",
                table: "ChangeNarrativeVersion",
                column: "SupersedesVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeNarrativeVersion_TenantId",
                schema: "cm",
                table: "ChangeNarrativeVersion",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeNarrativeVersion_UpdatedByPersonId",
                schema: "cm",
                table: "ChangeNarrativeVersion",
                column: "UpdatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "UX_ChangeNarrativeVersion_Narrative_VersionNumber",
                schema: "cm",
                table: "ChangeNarrativeVersion",
                columns: new[] { "ChangeNarrativeId", "VersionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_InformationConfidenceType_Code",
                schema: "ref",
                table: "InformationConfidenceType",
                column: "Code",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_ChangeNarrative_CurrentApprovedVersion",
                schema: "cm",
                table: "ChangeNarrative",
                column: "CurrentApprovedVersionId",
                principalSchema: "cm",
                principalTable: "ChangeNarrativeVersion",
                principalColumn: "ChangeNarrativeVersionId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ChangeNarrative_CurrentDraftVersion",
                schema: "cm",
                table: "ChangeNarrative",
                column: "CurrentDraftVersionId",
                principalSchema: "cm",
                principalTable: "ChangeNarrativeVersion",
                principalColumn: "ChangeNarrativeVersionId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ChangeNarrative_CurrentApprovedVersion",
                schema: "cm",
                table: "ChangeNarrative");

            migrationBuilder.DropForeignKey(
                name: "FK_ChangeNarrative_CurrentDraftVersion",
                schema: "cm",
                table: "ChangeNarrative");

            migrationBuilder.DropTable(
                name: "ChangeNarrativeVersion",
                schema: "cm");

            migrationBuilder.DropTable(
                name: "ChangeNarrative",
                schema: "cm");

            migrationBuilder.DropTable(
                name: "InformationConfidenceType",
                schema: "ref");

            migrationBuilder.DropTable(
                name: "ChangeNarrativeStatusType",
                schema: "ref");
        }
    }
}
