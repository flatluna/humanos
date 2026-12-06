using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddUniqueMilestoneArtifactLabelIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "UX_ProjectMilestoneArtifact_Milestone_Label_WhenNotDeleted",
                schema: "cm",
                table: "ProjectMilestoneArtifact",
                columns: new[] { "ProjectMilestoneId", "Label" },
                unique: true,
                filter: "[IsDeleted] = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_ProjectMilestoneArtifact_Milestone_Label_WhenNotDeleted",
                schema: "cm",
                table: "ProjectMilestoneArtifact");
        }
    }
}
