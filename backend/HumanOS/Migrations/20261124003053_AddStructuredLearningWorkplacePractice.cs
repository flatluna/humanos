using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Migrations
{
    /// <inheritdoc />
    public partial class AddStructuredLearningWorkplacePractice : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StructuredLearningWorkplacePractice",
                schema: "dbo",
                columns: table => new
                {
                    StructuredLearningWorkplacePracticeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWID()"),
                    StructuredLearningDocumentSectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PracticeTitle = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Instructions = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ExpectedArtifact = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    EvidenceModality = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CriteriaJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConstraintsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CompletionGuidance = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CriteriaVersion = table.Column<int>(type: "int", nullable: false),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StructuredLearningWorkplacePractice", x => x.StructuredLearningWorkplacePracticeId);
                    table.ForeignKey(
                        name: "FK_StructuredLearningWorkplacePractice_Section",
                        column: x => x.StructuredLearningDocumentSectionId,
                        principalSchema: "dbo",
                        principalTable: "StructuredLearningDocumentSection",
                        principalColumn: "StructuredLearningDocumentSectionId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StructuredLearningWorkplacePracticeAttempt",
                schema: "dbo",
                columns: table => new
                {
                    StructuredLearningWorkplacePracticeAttemptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWID()"),
                    StructuredLearningWorkplacePracticeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AttemptNumber = table.Column<int>(type: "int", nullable: false),
                    EvidenceModality = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SubmittedEvidenceText = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CriteriaResultsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    OverallFeedback = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    StrengthsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ImprovementAreasJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SuggestedNextAttempt = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    RequiresHumanReview = table.Column<bool>(type: "bit", nullable: false),
                    HumanReviewReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    SubmittedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StructuredLearningWorkplacePracticeAttempt", x => x.StructuredLearningWorkplacePracticeAttemptId);
                    table.ForeignKey(
                        name: "FK_StructuredLearningWorkplacePracticeAttempt_Practice",
                        column: x => x.StructuredLearningWorkplacePracticeId,
                        principalSchema: "dbo",
                        principalTable: "StructuredLearningWorkplacePractice",
                        principalColumn: "StructuredLearningWorkplacePracticeId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StructuredLearningWorkplacePractice_Section_Person",
                schema: "dbo",
                table: "StructuredLearningWorkplacePractice",
                columns: new[] { "StructuredLearningDocumentSectionId", "PersonId" });

            migrationBuilder.CreateIndex(
                name: "IX_StructuredLearningWorkplacePracticeAttempt_Practice_AttemptNumber",
                schema: "dbo",
                table: "StructuredLearningWorkplacePracticeAttempt",
                columns: new[] { "StructuredLearningWorkplacePracticeId", "AttemptNumber" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StructuredLearningWorkplacePracticeAttempt",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "StructuredLearningWorkplacePractice",
                schema: "dbo");
        }
    }
}
