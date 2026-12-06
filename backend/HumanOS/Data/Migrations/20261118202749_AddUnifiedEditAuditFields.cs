using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddUnifiedEditAuditFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "EditedByEmail",
                table: "StructuredLearningSectionTextVersions",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Instruction",
                table: "StructuredLearningSectionStepContentVersions",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EditedByEmail",
                schema: "dbo",
                table: "StructuredLearningIllustration",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EditedByEmail",
                table: "StructuredLearningSectionTextVersions");

            migrationBuilder.DropColumn(
                name: "Instruction",
                table: "StructuredLearningSectionStepContentVersions");

            migrationBuilder.DropColumn(
                name: "EditedByEmail",
                schema: "dbo",
                table: "StructuredLearningIllustration");
        }
    }
}
