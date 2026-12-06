using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Migrations
{
    /// <inheritdoc />
    public partial class AddStructuredLearningQaTokenBreakdown : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "QuestionTextTokens",
                table: "StructuredLearningEngramRuntimeUsages",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ReasoningOutputTokens",
                table: "StructuredLearningEngramRuntimeUsages",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ResponseTextTokens",
                table: "StructuredLearningEngramRuntimeUsages",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "QuestionTextTokens",
                table: "StructuredLearningEngramRuntimeUsages");

            migrationBuilder.DropColumn(
                name: "ReasoningOutputTokens",
                table: "StructuredLearningEngramRuntimeUsages");

            migrationBuilder.DropColumn(
                name: "ResponseTextTokens",
                table: "StructuredLearningEngramRuntimeUsages");
        }
    }
}
