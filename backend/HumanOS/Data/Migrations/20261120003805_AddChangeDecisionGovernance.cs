using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddChangeDecisionGovernance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ChangeDecision_Conditions_RequiredForConditionalApprove",
                schema: "cm",
                table: "ChangeDecision");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ChangeDecision_DecisionReason_NotEmpty",
                schema: "cm",
                table: "ChangeDecision");

            migrationBuilder.AlterColumn<short>(
                name: "DecisionTypeId",
                schema: "cm",
                table: "ChangeDecision",
                type: "smallint",
                nullable: true,
                oldClrType: typeof(short),
                oldType: "smallint");

            migrationBuilder.AlterColumn<string>(
                name: "DecisionReason",
                schema: "cm",
                table: "ChangeDecision",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(2000)",
                oldMaxLength: 2000);

            migrationBuilder.AddColumn<bool>(
                name: "IsDraft",
                schema: "cm",
                table: "ChangeDecision",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ReadinessStatusAtDecisionCode",
                schema: "cm",
                table: "ChangeDecision",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ResubmissionAllowed",
                schema: "cm",
                table: "ChangeDecision",
                type: "bit",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ChangeDecisionItem",
                schema: "cm",
                columns: table => new
                {
                    ChangeDecisionItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    ChangeDecisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemTypeCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    SourceStepCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    AssignedOwnerPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DueAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    ResolutionRequirementCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    StatusCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "OPEN"),
                    ResolvedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    ResolutionNotes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChangeDecisionItem", x => x.ChangeDecisionItemId);
                    table.CheckConstraint("CK_ChangeDecisionItem_ResolutionRequirement", "[ResolutionRequirementCode] IS NULL OR [ResolutionRequirementCode] IN ('BEFORE_ACTIVATION', 'BEFORE_MEASUREMENT', 'BY_DATE', 'BEFORE_NEXT_REVIEW')");
                    table.CheckConstraint("CK_ChangeDecisionItem_Status", "[StatusCode] IN ('OPEN', 'RESOLVED', 'WAIVED', 'CANCELED')");
                    table.CheckConstraint("CK_ChangeDecisionItem_Type", "[ItemTypeCode] IN ('CONDITION', 'REQUESTED_CHANGE')");
                    table.ForeignKey(
                        name: "FK_ChangeDecisionItem_AssignedOwnerPerson",
                        column: x => x.AssignedOwnerPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeDecisionItem_ChangeDecision",
                        column: x => x.ChangeDecisionId,
                        principalSchema: "cm",
                        principalTable: "ChangeDecision",
                        principalColumn: "ChangeDecisionId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_ChangeDecision_Conditions_RequiredForConditionalApprove",
                schema: "cm",
                table: "ChangeDecision",
                sql: "[IsDraft] = 1 OR [DecisionTypeId] <> 2 OR ([Conditions] IS NOT NULL AND LEN(TRIM([Conditions])) > 0)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ChangeDecision_DecisionReason_NotEmpty",
                schema: "cm",
                table: "ChangeDecision",
                sql: "[IsDraft] = 1 OR ([DecisionReason] IS NOT NULL AND LEN(TRIM([DecisionReason])) > 0)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ChangeDecision_DecisionType_RequiredWhenRecorded",
                schema: "cm",
                table: "ChangeDecision",
                sql: "[IsDraft] = 1 OR [DecisionTypeId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeDecisionItem_AssignedOwnerPersonId",
                schema: "cm",
                table: "ChangeDecisionItem",
                column: "AssignedOwnerPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeDecisionItem_ChangeDecisionId",
                schema: "cm",
                table: "ChangeDecisionItem",
                column: "ChangeDecisionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ChangeDecisionItem",
                schema: "cm");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ChangeDecision_Conditions_RequiredForConditionalApprove",
                schema: "cm",
                table: "ChangeDecision");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ChangeDecision_DecisionReason_NotEmpty",
                schema: "cm",
                table: "ChangeDecision");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ChangeDecision_DecisionType_RequiredWhenRecorded",
                schema: "cm",
                table: "ChangeDecision");

            migrationBuilder.DropColumn(
                name: "IsDraft",
                schema: "cm",
                table: "ChangeDecision");

            migrationBuilder.DropColumn(
                name: "ReadinessStatusAtDecisionCode",
                schema: "cm",
                table: "ChangeDecision");

            migrationBuilder.DropColumn(
                name: "ResubmissionAllowed",
                schema: "cm",
                table: "ChangeDecision");

            migrationBuilder.AlterColumn<short>(
                name: "DecisionTypeId",
                schema: "cm",
                table: "ChangeDecision",
                type: "smallint",
                nullable: false,
                defaultValue: (short)0,
                oldClrType: typeof(short),
                oldType: "smallint",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "DecisionReason",
                schema: "cm",
                table: "ChangeDecision",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(2000)",
                oldMaxLength: 2000,
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_ChangeDecision_Conditions_RequiredForConditionalApprove",
                schema: "cm",
                table: "ChangeDecision",
                sql: "[DecisionTypeId] <> 2 OR ([Conditions] IS NOT NULL AND LEN(TRIM([Conditions])) > 0)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ChangeDecision_DecisionReason_NotEmpty",
                schema: "cm",
                table: "ChangeDecision",
                sql: "LEN(TRIM([DecisionReason])) > 0");
        }
    }
}
