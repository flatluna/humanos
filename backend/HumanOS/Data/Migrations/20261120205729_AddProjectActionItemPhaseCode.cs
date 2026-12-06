using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProjectActionItemPhaseCode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PhaseCode",
                schema: "cm",
                table: "ProjectActionItem",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Design");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ProjectActionItem_PhaseCode",
                schema: "cm",
                table: "ProjectActionItem",
                sql: "[PhaseCode] IN ('Initiate', 'Design', 'Develop', 'Deploy', 'Stabilize')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ProjectActionItem_PhaseCode",
                schema: "cm",
                table: "ProjectActionItem");

            migrationBuilder.DropColumn(
                name: "PhaseCode",
                schema: "cm",
                table: "ProjectActionItem");
        }
    }
}
