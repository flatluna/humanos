using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Migrations
{
    /// <inheritdoc />
    public partial class AddStructuredLearningRealtimeCachedBreakdown : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CachedAudioInputTokens",
                table: "StructuredLearningEngramRuntimeUsages",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "CachedTextInputTokens",
                table: "StructuredLearningEngramRuntimeUsages",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CachedAudioInputTokens",
                table: "StructuredLearningEngramRuntimeUsages");

            migrationBuilder.DropColumn(
                name: "CachedTextInputTokens",
                table: "StructuredLearningEngramRuntimeUsages");
        }
    }
}
