using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddRoleCardAndTargetBehaviorRoleCardFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsLeftBehind",
                schema: "cm",
                table: "TargetBehavior",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Occurrence",
                schema: "cm",
                table: "TargetBehavior",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RelatedOutcomeMetricId",
                schema: "cm",
                table: "TargetBehavior",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReleaseMilestoneId",
                schema: "cm",
                table: "TargetBehavior",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SoundsLike",
                schema: "cm",
                table: "TargetBehavior",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TransitionType",
                schema: "cm",
                table: "TargetBehavior",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "RoleCard",
                schema: "dbo",
                columns: table => new
                {
                    RoleCardId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NarrativeVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    JobRoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Draft"),
                    RoleChangeSummary = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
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
                    table.PrimaryKey("PK_RoleCard", x => x.RoleCardId);
                    table.CheckConstraint("CK_RoleCard_DeletedState", "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
                    table.CheckConstraint("CK_RoleCard_Status", "[Status] IN ('Draft', 'Published', 'Retired')");
                    table.ForeignKey(
                        name: "FK_RoleCard_CreatedByPerson",
                        column: x => x.CreatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoleCard_DeletedByPerson",
                        column: x => x.DeletedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoleCard_JobRole",
                        column: x => x.JobRoleId,
                        principalSchema: "dbo",
                        principalTable: "JobRole",
                        principalColumn: "JobRoleId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoleCard_NarrativeVersion",
                        column: x => x.NarrativeVersionId,
                        principalSchema: "cm",
                        principalTable: "ChangeNarrativeVersion",
                        principalColumn: "ChangeNarrativeVersionId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoleCard_UpdatedByPerson",
                        column: x => x.UpdatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RoleCardPersonAssignment",
                schema: "dbo",
                columns: table => new
                {
                    RoleCardPersonAssignmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    RoleCardId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenureStartUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false),
                    EndedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoleCardPersonAssignment", x => x.RoleCardPersonAssignmentId);
                    table.CheckConstraint("CK_RoleCardPersonAssignment_EndedAtUtc_AfterTenureStart", "[EndedAtUtc] IS NULL OR [EndedAtUtc] >= [TenureStartUtc]");
                    table.ForeignKey(
                        name: "FK_RoleCardPersonAssignment_CreatedByPerson",
                        column: x => x.CreatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoleCardPersonAssignment_Person",
                        column: x => x.PersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoleCardPersonAssignment_RoleCard",
                        column: x => x.RoleCardId,
                        principalSchema: "dbo",
                        principalTable: "RoleCard",
                        principalColumn: "RoleCardId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TargetBehavior_RelatedOutcomeMetricId",
                schema: "cm",
                table: "TargetBehavior",
                column: "RelatedOutcomeMetricId");

            migrationBuilder.CreateIndex(
                name: "IX_TargetBehavior_ReleaseMilestoneId",
                schema: "cm",
                table: "TargetBehavior",
                column: "ReleaseMilestoneId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TargetBehavior_IsLeftBehind_Occurrence",
                schema: "cm",
                table: "TargetBehavior",
                sql: "[IsLeftBehind] = 0 OR [Occurrence] = 'Today'");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TargetBehavior_Occurrence",
                schema: "cm",
                table: "TargetBehavior",
                sql: "[Occurrence] IS NULL OR [Occurrence] IN ('Today', 'Tomorrow', 'Both')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TargetBehavior_TransitionType",
                schema: "cm",
                table: "TargetBehavior",
                sql: "[TransitionType] IS NULL OR [TransitionType] IN ('Evolve', 'Redeploy', 'Emerge')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TargetBehavior_TransitionType_Occurrence",
                schema: "cm",
                table: "TargetBehavior",
                sql: "[TransitionType] IS NULL OR [Occurrence] IN ('Tomorrow', 'Both')");

            migrationBuilder.CreateIndex(
                name: "IX_RoleCard_CreatedByPersonId",
                schema: "dbo",
                table: "RoleCard",
                column: "CreatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_RoleCard_DeletedByPersonId",
                schema: "dbo",
                table: "RoleCard",
                column: "DeletedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_RoleCard_JobRoleId",
                schema: "dbo",
                table: "RoleCard",
                column: "JobRoleId");

            migrationBuilder.CreateIndex(
                name: "IX_RoleCard_TenantId",
                schema: "dbo",
                table: "RoleCard",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_RoleCard_UpdatedByPersonId",
                schema: "dbo",
                table: "RoleCard",
                column: "UpdatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "UX_RoleCard_NarrativeVersion_JobRole",
                schema: "dbo",
                table: "RoleCard",
                columns: new[] { "NarrativeVersionId", "JobRoleId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RoleCardPersonAssignment_CreatedByPersonId",
                schema: "dbo",
                table: "RoleCardPersonAssignment",
                column: "CreatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_RoleCardPersonAssignment_PersonId",
                schema: "dbo",
                table: "RoleCardPersonAssignment",
                column: "PersonId");

            migrationBuilder.CreateIndex(
                name: "IX_RoleCardPersonAssignment_RoleCard_Person_Active",
                schema: "dbo",
                table: "RoleCardPersonAssignment",
                columns: new[] { "RoleCardId", "PersonId", "IsActive" });

            migrationBuilder.AddForeignKey(
                name: "FK_TargetBehavior_RelatedOutcomeMetric",
                schema: "cm",
                table: "TargetBehavior",
                column: "RelatedOutcomeMetricId",
                principalSchema: "cm",
                principalTable: "OutcomeMetric",
                principalColumn: "OutcomeMetricId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TargetBehavior_ReleaseMilestone",
                schema: "cm",
                table: "TargetBehavior",
                column: "ReleaseMilestoneId",
                principalSchema: "cm",
                principalTable: "ProjectMilestone",
                principalColumn: "ProjectMilestoneId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TargetBehavior_RelatedOutcomeMetric",
                schema: "cm",
                table: "TargetBehavior");

            migrationBuilder.DropForeignKey(
                name: "FK_TargetBehavior_ReleaseMilestone",
                schema: "cm",
                table: "TargetBehavior");

            migrationBuilder.DropTable(
                name: "RoleCardPersonAssignment",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "RoleCard",
                schema: "dbo");

            migrationBuilder.DropIndex(
                name: "IX_TargetBehavior_RelatedOutcomeMetricId",
                schema: "cm",
                table: "TargetBehavior");

            migrationBuilder.DropIndex(
                name: "IX_TargetBehavior_ReleaseMilestoneId",
                schema: "cm",
                table: "TargetBehavior");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TargetBehavior_IsLeftBehind_Occurrence",
                schema: "cm",
                table: "TargetBehavior");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TargetBehavior_Occurrence",
                schema: "cm",
                table: "TargetBehavior");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TargetBehavior_TransitionType",
                schema: "cm",
                table: "TargetBehavior");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TargetBehavior_TransitionType_Occurrence",
                schema: "cm",
                table: "TargetBehavior");

            migrationBuilder.DropColumn(
                name: "IsLeftBehind",
                schema: "cm",
                table: "TargetBehavior");

            migrationBuilder.DropColumn(
                name: "Occurrence",
                schema: "cm",
                table: "TargetBehavior");

            migrationBuilder.DropColumn(
                name: "RelatedOutcomeMetricId",
                schema: "cm",
                table: "TargetBehavior");

            migrationBuilder.DropColumn(
                name: "ReleaseMilestoneId",
                schema: "cm",
                table: "TargetBehavior");

            migrationBuilder.DropColumn(
                name: "SoundsLike",
                schema: "cm",
                table: "TargetBehavior");

            migrationBuilder.DropColumn(
                name: "TransitionType",
                schema: "cm",
                table: "TargetBehavior");
        }
    }
}
