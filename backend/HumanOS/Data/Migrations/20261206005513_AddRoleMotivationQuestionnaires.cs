using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddRoleMotivationQuestionnaires : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RoleMotivationQuestionnaire",
                schema: "cm",
                columns: table => new
                {
                    QuestionnaireId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InitiativeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoleCardId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoleCardVersion = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    TemplateVersion = table.Column<int>(type: "int", nullable: false),
                    LanguageCode = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    ContextJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    QuestionnaireJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    GeneratedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    GeneratedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApprovedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    ApprovedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovalNotes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoleMotivationQuestionnaire", x => x.QuestionnaireId);
                    table.ForeignKey(
                        name: "FK_RoleMotivationQuestionnaire_Person_ApprovedByPersonId",
                        column: x => x.ApprovedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoleMotivationQuestionnaire_Person_GeneratedByPersonId",
                        column: x => x.GeneratedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoleMotivationQuestionnaire_RoleCard_RoleCardId",
                        column: x => x.RoleCardId,
                        principalSchema: "dbo",
                        principalTable: "RoleCard",
                        principalColumn: "RoleCardId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoleMotivationQuestionnaire_TransformationInitiative_InitiativeId",
                        column: x => x.InitiativeId,
                        principalSchema: "cm",
                        principalTable: "TransformationInitiative",
                        principalColumn: "InitiativeId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RoleMotivationQuestionnaire_ApprovedByPersonId",
                schema: "cm",
                table: "RoleMotivationQuestionnaire",
                column: "ApprovedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_RoleMotivationQuestionnaire_GeneratedByPersonId",
                schema: "cm",
                table: "RoleMotivationQuestionnaire",
                column: "GeneratedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_RoleMotivationQuestionnaire_InitiativeId_Status",
                schema: "cm",
                table: "RoleMotivationQuestionnaire",
                columns: new[] { "InitiativeId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_RoleMotivationQuestionnaire_Version",
                schema: "cm",
                table: "RoleMotivationQuestionnaire",
                columns: new[] { "RoleCardId", "RoleCardVersion", "TemplateVersion", "LanguageCode" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RoleMotivationQuestionnaire",
                schema: "cm");
        }
    }
}
