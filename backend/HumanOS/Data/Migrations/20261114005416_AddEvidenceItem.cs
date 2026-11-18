using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddEvidenceItem : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "evidence");

            migrationBuilder.CreateTable(
                name: "EvidenceType",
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
                    table.PrimaryKey("PK_EvidenceType", x => x.TypeId);
                    table.CheckConstraint("CK_EvidenceType_Code_NotEmpty", "LEN(TRIM([Code])) > 0");
                    table.CheckConstraint("CK_EvidenceType_SortOrder_Positive", "[SortOrder] > 0");
                });

            migrationBuilder.CreateTable(
                name: "EvidenceItem",
                schema: "evidence",
                columns: table => new
                {
                    EvidenceItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InitiativeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TargetEntityType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    TargetEntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EvidenceTypeId = table.Column<short>(type: "smallint", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    SourceSystemTypeId = table.Column<short>(type: "smallint", nullable: false),
                    SourceRecordKey = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    BlobUri = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ContentHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    CapturedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    IsValidated = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    ValidatedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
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
                    table.PrimaryKey("PK_EvidenceItem", x => x.EvidenceItemId);
                    table.CheckConstraint("CK_EvidenceItem_DeletedState", "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
                    table.CheckConstraint("CK_EvidenceItem_TargetEntityType_Allowed", "[TargetEntityType] IN ('NARRATIVE_VERSION', 'SCOPE', 'BEHAVIOR', 'OUTCOME_METRIC', 'DECISION')");
                    table.CheckConstraint("CK_EvidenceItem_Title_NotEmpty", "LEN(TRIM([Title])) > 0");
                    table.CheckConstraint("CK_EvidenceItem_ValidatedByPerson_RequiredWhenValidated", "([IsValidated] = 0 AND [ValidatedByPersonId] IS NULL) OR ([IsValidated] = 1 AND [ValidatedByPersonId] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_EvidenceItem_CreatedByPerson",
                        column: x => x.CreatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EvidenceItem_DeletedByPerson",
                        column: x => x.DeletedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EvidenceItem_EvidenceType",
                        column: x => x.EvidenceTypeId,
                        principalSchema: "ref",
                        principalTable: "EvidenceType",
                        principalColumn: "TypeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EvidenceItem_Initiative",
                        column: x => x.InitiativeId,
                        principalSchema: "cm",
                        principalTable: "TransformationInitiative",
                        principalColumn: "InitiativeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EvidenceItem_SourceSystemType",
                        column: x => x.SourceSystemTypeId,
                        principalSchema: "ref",
                        principalTable: "SourceSystemType",
                        principalColumn: "TypeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EvidenceItem_UpdatedByPerson",
                        column: x => x.UpdatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EvidenceItem_ValidatedByPerson",
                        column: x => x.ValidatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "ref",
                table: "EvidenceType",
                columns: new[] { "TypeId", "Code", "CreatedAtUtc", "Description", "IsActive", "IsSystem", "Name", "SortOrder" },
                values: new object[,]
                {
                    { (short)1, "DOCUMENT", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "A document artifact (policy, procedure, memo, etc.).", true, true, "Document", (short)1 },
                    { (short)2, "METRIC", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "A quantitative data point or dataset extract.", true, true, "Metric", (short)2 },
                    { (short)3, "REPORT", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "A formal analysis or summary report.", true, true, "Report", (short)3 },
                    { (short)4, "INTERVIEW", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Notes or transcript from a stakeholder interview.", true, true, "Interview", (short)4 },
                    { (short)5, "OBSERVATION", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Direct observation of current-state behavior or process.", true, true, "Observation", (short)5 },
                    { (short)6, "ASSESSMENT", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "A structured assessment or scored evaluation.", true, true, "Assessment", (short)6 },
                    { (short)7, "SYSTEM_RECORD", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "An authoritative record pulled directly from a source system.", true, true, "System Record", (short)7 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_EvidenceItem_CreatedByPersonId",
                schema: "evidence",
                table: "EvidenceItem",
                column: "CreatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_EvidenceItem_DeletedByPersonId",
                schema: "evidence",
                table: "EvidenceItem",
                column: "DeletedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_EvidenceItem_EvidenceTypeId",
                schema: "evidence",
                table: "EvidenceItem",
                column: "EvidenceTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_EvidenceItem_InitiativeId",
                schema: "evidence",
                table: "EvidenceItem",
                column: "InitiativeId");

            migrationBuilder.CreateIndex(
                name: "IX_EvidenceItem_SourceSystemTypeId",
                schema: "evidence",
                table: "EvidenceItem",
                column: "SourceSystemTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_EvidenceItem_TargetEntityType_TargetEntityId",
                schema: "evidence",
                table: "EvidenceItem",
                columns: new[] { "TargetEntityType", "TargetEntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_EvidenceItem_TenantId",
                schema: "evidence",
                table: "EvidenceItem",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_EvidenceItem_UpdatedByPersonId",
                schema: "evidence",
                table: "EvidenceItem",
                column: "UpdatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_EvidenceItem_ValidatedByPersonId",
                schema: "evidence",
                table: "EvidenceItem",
                column: "ValidatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "UX_EvidenceType_Code",
                schema: "ref",
                table: "EvidenceType",
                column: "Code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EvidenceItem",
                schema: "evidence");

            migrationBuilder.DropTable(
                name: "EvidenceType",
                schema: "ref");
        }
    }
}
