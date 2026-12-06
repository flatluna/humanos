using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProjectRoleImpact : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ProjectRoleImpact",
                schema: "cm",
                columns: table => new
                {
                    ProjectRoleImpactId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProjectActionItemGapAnalysisId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    JobRoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RoleName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ImpactSummary = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    RelatedChangeTopicsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    WhyItMatters = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    NewStepsCount = table.Column<int>(type: "int", nullable: false),
                    ModifiedStepsCount = table.Column<int>(type: "int", nullable: false),
                    StatusCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ConsolidatedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ConsolidatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    ValidatedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ValidatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    ValidationNotes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ApprovedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    ApprovalNotes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectRoleImpact", x => x.ProjectRoleImpactId);
                    table.CheckConstraint("CK_ProjectRoleImpact_StatusCode", "([StatusCode] IN ('Proposed','UnderReview','Validated','Approved','Rejected'))");
                    table.ForeignKey(
                        name: "FK_ProjectRoleImpact_ApprovedByPerson",
                        column: x => x.ApprovedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectRoleImpact_ConsolidatedByPerson",
                        column: x => x.ConsolidatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectRoleImpact_CreatedByPerson",
                        column: x => x.CreatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectRoleImpact_GapAnalysis",
                        column: x => x.ProjectActionItemGapAnalysisId,
                        principalSchema: "cm",
                        principalTable: "ProjectActionItemGapAnalysis",
                        principalColumn: "ProjectActionItemGapAnalysisId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectRoleImpact_JobRole",
                        column: x => x.JobRoleId,
                        principalSchema: "dbo",
                        principalTable: "JobRole",
                        principalColumn: "JobRoleId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectRoleImpact_UpdatedByPerson",
                        column: x => x.UpdatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectRoleImpact_ValidatedByPerson",
                        column: x => x.ValidatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProjectRoleImpact_ApprovedByPersonId",
                schema: "cm",
                table: "ProjectRoleImpact",
                column: "ApprovedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectRoleImpact_ConsolidatedByPersonId",
                schema: "cm",
                table: "ProjectRoleImpact",
                column: "ConsolidatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectRoleImpact_CreatedByPersonId",
                schema: "cm",
                table: "ProjectRoleImpact",
                column: "CreatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectRoleImpact_JobRole_Status",
                schema: "cm",
                table: "ProjectRoleImpact",
                columns: new[] { "JobRoleId", "StatusCode" });

            migrationBuilder.CreateIndex(
                name: "IX_ProjectRoleImpact_TenantId",
                schema: "cm",
                table: "ProjectRoleImpact",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectRoleImpact_UpdatedByPersonId",
                schema: "cm",
                table: "ProjectRoleImpact",
                column: "UpdatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectRoleImpact_ValidatedByPersonId",
                schema: "cm",
                table: "ProjectRoleImpact",
                column: "ValidatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "UX_ProjectRoleImpact_GapAnalysis_Role",
                schema: "cm",
                table: "ProjectRoleImpact",
                columns: new[] { "ProjectActionItemGapAnalysisId", "JobRoleId", "RoleName" },
                unique: true,
                filter: "[JobRoleId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProjectRoleImpact",
                schema: "cm");
        }
    }
}
