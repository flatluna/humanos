using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProjectActionItemGapAnalysis : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ProjectActionItemGapAnalysis",
                schema: "cm",
                columns: table => new
                {
                    ProjectActionItemGapAnalysisId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProjectActionItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BeforeArtifactId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AfterArtifactId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SummaryText = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ChangesJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ImpactedRolesJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    GeneratedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    GeneratedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    DeletedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectActionItemGapAnalysis", x => x.ProjectActionItemGapAnalysisId);
                    table.CheckConstraint("CK_ProjectActionItemGapAnalysis_DeletedState", "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_ProjectActionItemGapAnalysis_AfterArtifact",
                        column: x => x.AfterArtifactId,
                        principalSchema: "cm",
                        principalTable: "ProjectMilestoneArtifact",
                        principalColumn: "ProjectMilestoneArtifactId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectActionItemGapAnalysis_BeforeArtifact",
                        column: x => x.BeforeArtifactId,
                        principalSchema: "cm",
                        principalTable: "ProjectMilestoneArtifact",
                        principalColumn: "ProjectMilestoneArtifactId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectActionItemGapAnalysis_DeletedByPerson",
                        column: x => x.DeletedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectActionItemGapAnalysis_GeneratedByPerson",
                        column: x => x.GeneratedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectActionItemGapAnalysis_ProjectActionItem",
                        column: x => x.ProjectActionItemId,
                        principalSchema: "cm",
                        principalTable: "ProjectActionItem",
                        principalColumn: "ProjectActionItemId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProjectActionItemGapAnalysis_ActionItem_IsDeleted",
                schema: "cm",
                table: "ProjectActionItemGapAnalysis",
                columns: new[] { "ProjectActionItemId", "IsDeleted" });

            migrationBuilder.CreateIndex(
                name: "IX_ProjectActionItemGapAnalysis_AfterArtifactId",
                schema: "cm",
                table: "ProjectActionItemGapAnalysis",
                column: "AfterArtifactId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectActionItemGapAnalysis_BeforeArtifactId",
                schema: "cm",
                table: "ProjectActionItemGapAnalysis",
                column: "BeforeArtifactId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectActionItemGapAnalysis_DeletedByPersonId",
                schema: "cm",
                table: "ProjectActionItemGapAnalysis",
                column: "DeletedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectActionItemGapAnalysis_GeneratedByPersonId",
                schema: "cm",
                table: "ProjectActionItemGapAnalysis",
                column: "GeneratedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectActionItemGapAnalysis_TenantId",
                schema: "cm",
                table: "ProjectActionItemGapAnalysis",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProjectActionItemGapAnalysis",
                schema: "cm");
        }
    }
}
