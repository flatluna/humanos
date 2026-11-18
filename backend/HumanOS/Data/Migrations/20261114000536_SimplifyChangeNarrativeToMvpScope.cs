using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class SimplifyChangeNarrativeToMvpScope : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ChangeNarrativeVersion_ChangeNarrative",
                schema: "cm",
                table: "ChangeNarrativeVersion");

            migrationBuilder.DropTable(
                name: "ChangeNarrative",
                schema: "cm");

            migrationBuilder.RenameColumn(
                name: "ChangeNarrativeId",
                schema: "cm",
                table: "ChangeNarrativeVersion",
                newName: "InitiativeId");

            migrationBuilder.RenameIndex(
                name: "UX_ChangeNarrativeVersion_Narrative_VersionNumber",
                schema: "cm",
                table: "ChangeNarrativeVersion",
                newName: "UX_ChangeNarrativeVersion_Initiative_VersionNumber");

            migrationBuilder.AddForeignKey(
                name: "FK_ChangeNarrativeVersion_Initiative",
                schema: "cm",
                table: "ChangeNarrativeVersion",
                column: "InitiativeId",
                principalSchema: "cm",
                principalTable: "TransformationInitiative",
                principalColumn: "InitiativeId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ChangeNarrativeVersion_Initiative",
                schema: "cm",
                table: "ChangeNarrativeVersion");

            migrationBuilder.RenameColumn(
                name: "InitiativeId",
                schema: "cm",
                table: "ChangeNarrativeVersion",
                newName: "ChangeNarrativeId");

            migrationBuilder.RenameIndex(
                name: "UX_ChangeNarrativeVersion_Initiative_VersionNumber",
                schema: "cm",
                table: "ChangeNarrativeVersion",
                newName: "UX_ChangeNarrativeVersion_Narrative_VersionNumber");

            migrationBuilder.CreateTable(
                name: "ChangeNarrative",
                schema: "cm",
                columns: table => new
                {
                    ChangeNarrativeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    BusinessOwnerPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CurrentApprovedVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CurrentDraftVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InitiativeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UpdatedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CorrelationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWID()"),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    DeletedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    NarrativeName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    NarrativeNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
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
                        name: "FK_ChangeNarrative_CurrentApprovedVersion",
                        column: x => x.CurrentApprovedVersionId,
                        principalSchema: "cm",
                        principalTable: "ChangeNarrativeVersion",
                        principalColumn: "ChangeNarrativeVersionId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeNarrative_CurrentDraftVersion",
                        column: x => x.CurrentDraftVersionId,
                        principalSchema: "cm",
                        principalTable: "ChangeNarrativeVersion",
                        principalColumn: "ChangeNarrativeVersionId",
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

            migrationBuilder.AddForeignKey(
                name: "FK_ChangeNarrativeVersion_ChangeNarrative",
                schema: "cm",
                table: "ChangeNarrativeVersion",
                column: "ChangeNarrativeId",
                principalSchema: "cm",
                principalTable: "ChangeNarrative",
                principalColumn: "ChangeNarrativeId",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
