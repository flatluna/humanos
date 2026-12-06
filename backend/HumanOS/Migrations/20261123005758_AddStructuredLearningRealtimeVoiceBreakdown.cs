using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Migrations
{
    /// <inheritdoc />
    public partial class AddStructuredLearningRealtimeVoiceBreakdown : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AudioInputTokens",
                table: "StructuredLearningEngramRuntimeUsages",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "AudioOutputTokens",
                table: "StructuredLearningEngramRuntimeUsages",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TextInputTokens",
                table: "StructuredLearningEngramRuntimeUsages",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TextOutputTokens",
                table: "StructuredLearningEngramRuntimeUsages",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "TranscriptionModel",
                table: "StructuredLearningEngramRuntimeUsages",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VoiceCallId",
                table: "StructuredLearningEngramRuntimeUsages",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_StructuredLearningEngramRuntimeUsages_VoiceCallId",
                table: "StructuredLearningEngramRuntimeUsages",
                column: "VoiceCallId",
                filter: "[VoiceCallId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StructuredLearningEngramRuntimeUsages_VoiceCallId",
                table: "StructuredLearningEngramRuntimeUsages");

            migrationBuilder.DropColumn(
                name: "AudioInputTokens",
                table: "StructuredLearningEngramRuntimeUsages");

            migrationBuilder.DropColumn(
                name: "AudioOutputTokens",
                table: "StructuredLearningEngramRuntimeUsages");

            migrationBuilder.DropColumn(
                name: "TextInputTokens",
                table: "StructuredLearningEngramRuntimeUsages");

            migrationBuilder.DropColumn(
                name: "TextOutputTokens",
                table: "StructuredLearningEngramRuntimeUsages");

            migrationBuilder.DropColumn(
                name: "TranscriptionModel",
                table: "StructuredLearningEngramRuntimeUsages");

            migrationBuilder.DropColumn(
                name: "VoiceCallId",
                table: "StructuredLearningEngramRuntimeUsages");
        }
    }
}
