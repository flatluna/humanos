using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCapabilityBuilding : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "InitiativeCapability",
                schema: "dbo",
                columns: table => new
                {
                    InitiativeCapabilityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InitiativeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Draft"),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ArchivedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    ArchivedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CorrelationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWID()"),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InitiativeCapability", x => x.InitiativeCapabilityId);
                    table.CheckConstraint("CK_InitiativeCapability_ArchivedState", "([Status] = 'Archived' AND [ArchivedAtUtc] IS NOT NULL AND [ArchivedByPersonId] IS NOT NULL) OR ([Status] <> 'Archived' AND [ArchivedAtUtc] IS NULL AND [ArchivedByPersonId] IS NULL)");
                    table.CheckConstraint("CK_InitiativeCapability_Description", "LEN(TRIM([Description])) > 0");
                    table.CheckConstraint("CK_InitiativeCapability_Name", "LEN(TRIM([Name])) > 0");
                    table.CheckConstraint("CK_InitiativeCapability_Status", "[Status] IN ('Draft', 'Active', 'Archived')");
                    table.ForeignKey(
                        name: "FK_InitiativeCapability_Person_ArchivedByPersonId",
                        column: x => x.ArchivedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InitiativeCapability_Person_CreatedByPersonId",
                        column: x => x.CreatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InitiativeCapability_Person_UpdatedByPersonId",
                        column: x => x.UpdatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InitiativeCapability_TransformationInitiative_InitiativeId",
                        column: x => x.InitiativeId,
                        principalSchema: "cm",
                        principalTable: "TransformationInitiative",
                        principalColumn: "InitiativeId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CapabilityEngram",
                schema: "dbo",
                columns: table => new
                {
                    CapabilityEngramId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    InitiativeCapabilityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StructuredLearningDocumentSectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RelationshipPurpose = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapabilityEngram", x => x.CapabilityEngramId);
                    table.ForeignKey(
                        name: "FK_CapabilityEngram_InitiativeCapability_InitiativeCapabilityId",
                        column: x => x.InitiativeCapabilityId,
                        principalSchema: "dbo",
                        principalTable: "InitiativeCapability",
                        principalColumn: "InitiativeCapabilityId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CapabilityEngram_Person_CreatedByPersonId",
                        column: x => x.CreatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CapabilityEngram_StructuredLearningDocumentSection_StructuredLearningDocumentSectionId",
                        column: x => x.StructuredLearningDocumentSectionId,
                        principalSchema: "dbo",
                        principalTable: "StructuredLearningDocumentSection",
                        principalColumn: "StructuredLearningDocumentSectionId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CapabilityExpectedAction",
                schema: "dbo",
                columns: table => new
                {
                    CapabilityExpectedActionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    InitiativeCapabilityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TargetBehaviorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapabilityExpectedAction", x => x.CapabilityExpectedActionId);
                    table.ForeignKey(
                        name: "FK_CapabilityExpectedAction_InitiativeCapability_InitiativeCapabilityId",
                        column: x => x.InitiativeCapabilityId,
                        principalSchema: "dbo",
                        principalTable: "InitiativeCapability",
                        principalColumn: "InitiativeCapabilityId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CapabilityExpectedAction_Person_CreatedByPersonId",
                        column: x => x.CreatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CapabilityExpectedAction_TargetBehavior_TargetBehaviorId",
                        column: x => x.TargetBehaviorId,
                        principalSchema: "cm",
                        principalTable: "TargetBehavior",
                        principalColumn: "TargetBehaviorId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CapabilityEngram_CreatedByPersonId",
                schema: "dbo",
                table: "CapabilityEngram",
                column: "CreatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_CapabilityEngram_SectionId",
                schema: "dbo",
                table: "CapabilityEngram",
                column: "StructuredLearningDocumentSectionId");

            migrationBuilder.CreateIndex(
                name: "UX_CapabilityEngram",
                schema: "dbo",
                table: "CapabilityEngram",
                columns: new[] { "InitiativeCapabilityId", "StructuredLearningDocumentSectionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CapabilityExpectedAction_CreatedByPersonId",
                schema: "dbo",
                table: "CapabilityExpectedAction",
                column: "CreatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_CapabilityExpectedAction_TargetBehaviorId",
                schema: "dbo",
                table: "CapabilityExpectedAction",
                column: "TargetBehaviorId");

            migrationBuilder.CreateIndex(
                name: "UX_CapabilityExpectedAction",
                schema: "dbo",
                table: "CapabilityExpectedAction",
                columns: new[] { "InitiativeCapabilityId", "TargetBehaviorId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InitiativeCapability_ArchivedByPersonId",
                schema: "dbo",
                table: "InitiativeCapability",
                column: "ArchivedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_InitiativeCapability_CreatedByPersonId",
                schema: "dbo",
                table: "InitiativeCapability",
                column: "CreatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_InitiativeCapability_Initiative_Status",
                schema: "dbo",
                table: "InitiativeCapability",
                columns: new[] { "InitiativeId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_InitiativeCapability_TenantId",
                schema: "dbo",
                table: "InitiativeCapability",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_InitiativeCapability_UpdatedByPersonId",
                schema: "dbo",
                table: "InitiativeCapability",
                column: "UpdatedByPersonId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CapabilityEngram",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "CapabilityExpectedAction",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "InitiativeCapability",
                schema: "dbo");
        }
    }
}
