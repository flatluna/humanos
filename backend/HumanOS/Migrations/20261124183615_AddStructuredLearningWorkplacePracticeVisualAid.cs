using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Migrations
{
    /// <inheritdoc />
    public partial class AddStructuredLearningWorkplacePracticeVisualAid : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "HasVisualAidImage",
                schema: "dbo",
                table: "StructuredLearningWorkplacePractice",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "VisualAidCaption",
                schema: "dbo",
                table: "StructuredLearningWorkplacePractice",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "HasVisualAidImage",
                schema: "dbo",
                table: "StructuredLearningWorkplacePractice");

            migrationBuilder.DropColumn(
                name: "VisualAidCaption",
                schema: "dbo",
                table: "StructuredLearningWorkplacePractice");
        }
    }
}
