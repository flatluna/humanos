using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class ReplaceProjectMilestoneDocumentWithArtifacts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProjectMilestone_DocumentUploadedByPerson",
                schema: "cm",
                table: "ProjectMilestone");

            migrationBuilder.DropIndex(
                name: "IX_ProjectMilestone_DocumentUploadedByPersonId",
                schema: "cm",
                table: "ProjectMilestone");

            migrationBuilder.DropColumn(
                name: "DocumentContentType",
                schema: "cm",
                table: "ProjectMilestone");

            migrationBuilder.DropColumn(
                name: "DocumentFileName",
                schema: "cm",
                table: "ProjectMilestone");

            migrationBuilder.DropColumn(
                name: "DocumentStoragePath",
                schema: "cm",
                table: "ProjectMilestone");

            migrationBuilder.DropColumn(
                name: "DocumentUploadedAtUtc",
                schema: "cm",
                table: "ProjectMilestone");

            migrationBuilder.DropColumn(
                name: "DocumentUploadedByPersonId",
                schema: "cm",
                table: "ProjectMilestone");

            migrationBuilder.CreateTable(
                name: "ProjectMilestoneArtifact",
                schema: "cm",
                columns: table => new
                {
                    ProjectMilestoneArtifactId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProjectMilestoneId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Label = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ArtifactTypeCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    StoragePath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    UploadedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UploadedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    DeletedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectMilestoneArtifact", x => x.ProjectMilestoneArtifactId);
                    table.CheckConstraint("CK_ProjectMilestoneArtifact_DeletedState", "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_ProjectMilestoneArtifact_DeletedByPerson",
                        column: x => x.DeletedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectMilestoneArtifact_ProjectMilestone",
                        column: x => x.ProjectMilestoneId,
                        principalSchema: "cm",
                        principalTable: "ProjectMilestone",
                        principalColumn: "ProjectMilestoneId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectMilestoneArtifact_UploadedByPerson",
                        column: x => x.UploadedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProjectMilestoneArtifact_DeletedByPersonId",
                schema: "cm",
                table: "ProjectMilestoneArtifact",
                column: "DeletedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectMilestoneArtifact_Milestone_UploadedAtUtc",
                schema: "cm",
                table: "ProjectMilestoneArtifact",
                columns: new[] { "ProjectMilestoneId", "UploadedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ProjectMilestoneArtifact_TenantId",
                schema: "cm",
                table: "ProjectMilestoneArtifact",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectMilestoneArtifact_UploadedByPersonId",
                schema: "cm",
                table: "ProjectMilestoneArtifact",
                column: "UploadedByPersonId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProjectMilestoneArtifact",
                schema: "cm");

            migrationBuilder.AddColumn<string>(
                name: "DocumentContentType",
                schema: "cm",
                table: "ProjectMilestone",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DocumentFileName",
                schema: "cm",
                table: "ProjectMilestone",
                type: "nvarchar(260)",
                maxLength: 260,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DocumentStoragePath",
                schema: "cm",
                table: "ProjectMilestone",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DocumentUploadedAtUtc",
                schema: "cm",
                table: "ProjectMilestone",
                type: "datetime2(7)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DocumentUploadedByPersonId",
                schema: "cm",
                table: "ProjectMilestone",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProjectMilestone_DocumentUploadedByPersonId",
                schema: "cm",
                table: "ProjectMilestone",
                column: "DocumentUploadedByPersonId");

            migrationBuilder.AddForeignKey(
                name: "FK_ProjectMilestone_DocumentUploadedByPerson",
                schema: "cm",
                table: "ProjectMilestone",
                column: "DocumentUploadedByPersonId",
                principalSchema: "dbo",
                principalTable: "Person",
                principalColumn: "PersonId",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
