using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddTargetBehavior : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TargetBehavior",
                schema: "cm",
                columns: table => new
                {
                    TargetBehaviorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NarrativeVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BehaviorCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ActorRoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TriggerStatement = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    BehaviorStatement = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    ExpectedOutput = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    StandardStatement = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    AntiBehaviorStatement = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    EvidenceRule = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    RequiredProficiencyLevel = table.Column<byte>(type: "tinyint", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CorrelationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWID()"),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    DeletedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TargetBehavior", x => x.TargetBehaviorId);
                    table.CheckConstraint("CK_TargetBehavior_BehaviorCode_NotEmpty", "LEN(TRIM([BehaviorCode])) > 0");
                    table.CheckConstraint("CK_TargetBehavior_BehaviorStatement_NotEmpty", "LEN(TRIM([BehaviorStatement])) > 0");
                    table.CheckConstraint("CK_TargetBehavior_DeletedState", "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
                    table.CheckConstraint("CK_TargetBehavior_EvidenceRule_NotEmpty", "LEN(TRIM([EvidenceRule])) > 0");
                    table.CheckConstraint("CK_TargetBehavior_RequiredProficiencyLevel_Range", "[RequiredProficiencyLevel] IS NULL OR [RequiredProficiencyLevel] BETWEEN 1 AND 5");
                    table.CheckConstraint("CK_TargetBehavior_TriggerStatement_NotEmpty", "LEN(TRIM([TriggerStatement])) > 0");
                    table.ForeignKey(
                        name: "FK_TargetBehavior_ActorRole",
                        column: x => x.ActorRoleId,
                        principalSchema: "dbo",
                        principalTable: "JobRole",
                        principalColumn: "JobRoleId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TargetBehavior_CreatedByPerson",
                        column: x => x.CreatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TargetBehavior_DeletedByPerson",
                        column: x => x.DeletedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TargetBehavior_NarrativeVersion",
                        column: x => x.NarrativeVersionId,
                        principalSchema: "cm",
                        principalTable: "ChangeNarrativeVersion",
                        principalColumn: "ChangeNarrativeVersionId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TargetBehavior_UpdatedByPerson",
                        column: x => x.UpdatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TargetBehavior_ActorRoleId",
                schema: "cm",
                table: "TargetBehavior",
                column: "ActorRoleId");

            migrationBuilder.CreateIndex(
                name: "IX_TargetBehavior_CreatedByPersonId",
                schema: "cm",
                table: "TargetBehavior",
                column: "CreatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_TargetBehavior_DeletedByPersonId",
                schema: "cm",
                table: "TargetBehavior",
                column: "DeletedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_TargetBehavior_TenantId",
                schema: "cm",
                table: "TargetBehavior",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_TargetBehavior_UpdatedByPersonId",
                schema: "cm",
                table: "TargetBehavior",
                column: "UpdatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "UX_TargetBehavior_NarrativeVersion_BehaviorCode",
                schema: "cm",
                table: "TargetBehavior",
                columns: new[] { "NarrativeVersionId", "BehaviorCode" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TargetBehavior",
                schema: "cm");
        }
    }
}
