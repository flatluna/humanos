using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class ReviseChangeNarrativeVersionMvpSpec : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ChangeNarrativeVersion_Assumptions_Json",
                schema: "cm",
                table: "ChangeNarrativeVersion");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ChangeNarrativeVersion_Constraints_Json",
                schema: "cm",
                table: "ChangeNarrativeVersion");

            migrationBuilder.DeleteData(
                schema: "ref",
                table: "InformationConfidenceType",
                keyColumn: "TypeId",
                keyValue: (short)2);

            migrationBuilder.DeleteData(
                schema: "ref",
                table: "InformationConfidenceType",
                keyColumn: "TypeId",
                keyValue: (short)3);

            migrationBuilder.DropColumn(
                name: "OutcomeSummary",
                schema: "cm",
                table: "ChangeNarrativeVersion");

            migrationBuilder.DropColumn(
                name: "ScopeSummary",
                schema: "cm",
                table: "ChangeNarrativeVersion");

            migrationBuilder.DropColumn(
                name: "TargetBehaviorSummary",
                schema: "cm",
                table: "ChangeNarrativeVersion");

            migrationBuilder.RenameColumn(
                name: "Constraints",
                schema: "cm",
                table: "ChangeNarrativeVersion",
                newName: "OpenQuestionsJson");

            migrationBuilder.RenameColumn(
                name: "Assumptions",
                schema: "cm",
                table: "ChangeNarrativeVersion",
                newName: "ConstraintsJson");

            migrationBuilder.AddColumn<string>(
                name: "AssumptionsJson",
                schema: "cm",
                table: "ChangeNarrativeVersion",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.UpdateData(
                schema: "ref",
                table: "ChangeNarrativeStatusType",
                keyColumn: "TypeId",
                keyValue: (short)3,
                column: "SortOrder",
                value: (short)4);

            migrationBuilder.UpdateData(
                schema: "ref",
                table: "ChangeNarrativeStatusType",
                keyColumn: "TypeId",
                keyValue: (short)4,
                column: "SortOrder",
                value: (short)6);

            migrationBuilder.InsertData(
                schema: "ref",
                table: "ChangeNarrativeStatusType",
                columns: new[] { "TypeId", "Code", "CreatedAtUtc", "Description", "IsActive", "IsSystem", "Name", "SortOrder" },
                values: new object[] { (short)6, "CONDITIONALLY_APPROVED", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Approved subject to listed conditions being met.", true, true, "Conditionally Approved", (short)3 });

            migrationBuilder.UpdateData(
                schema: "ref",
                table: "InformationConfidenceType",
                keyColumn: "TypeId",
                keyValue: (short)1,
                column: "SortOrder",
                value: (short)2);

            migrationBuilder.InsertData(
                schema: "ref",
                table: "InformationConfidenceType",
                columns: new[] { "TypeId", "Code", "CreatedAtUtc", "Description", "IsActive", "IsSystem", "Name", "SortOrder" },
                values: new object[,]
                {
                    { (short)4, "VERIFIED", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Confirmed against at least one evidence source.", true, true, "Verified", (short)1 },
                    { (short)5, "HYPOTHESIS", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "An educated guess, not yet checked against evidence.", true, true, "Hypothesis", (short)3 },
                    { (short)6, "TO_BE_DISCOVERED", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Not yet known; tracked as an open question.", true, true, "To Be Discovered", (short)4 }
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_ChangeNarrativeVersion_AssumptionsJson_Json",
                schema: "cm",
                table: "ChangeNarrativeVersion",
                sql: "[AssumptionsJson] IS NULL OR ISJSON([AssumptionsJson]) = 1");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ChangeNarrativeVersion_ConstraintsJson_Json",
                schema: "cm",
                table: "ChangeNarrativeVersion",
                sql: "[ConstraintsJson] IS NULL OR ISJSON([ConstraintsJson]) = 1");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ChangeNarrativeVersion_OpenQuestionsJson_Json",
                schema: "cm",
                table: "ChangeNarrativeVersion",
                sql: "[OpenQuestionsJson] IS NULL OR ISJSON([OpenQuestionsJson]) = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ChangeNarrativeVersion_AssumptionsJson_Json",
                schema: "cm",
                table: "ChangeNarrativeVersion");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ChangeNarrativeVersion_ConstraintsJson_Json",
                schema: "cm",
                table: "ChangeNarrativeVersion");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ChangeNarrativeVersion_OpenQuestionsJson_Json",
                schema: "cm",
                table: "ChangeNarrativeVersion");

            migrationBuilder.DeleteData(
                schema: "ref",
                table: "ChangeNarrativeStatusType",
                keyColumn: "TypeId",
                keyValue: (short)6);

            migrationBuilder.DeleteData(
                schema: "ref",
                table: "InformationConfidenceType",
                keyColumn: "TypeId",
                keyValue: (short)4);

            migrationBuilder.DeleteData(
                schema: "ref",
                table: "InformationConfidenceType",
                keyColumn: "TypeId",
                keyValue: (short)5);

            migrationBuilder.DeleteData(
                schema: "ref",
                table: "InformationConfidenceType",
                keyColumn: "TypeId",
                keyValue: (short)6);

            migrationBuilder.DropColumn(
                name: "AssumptionsJson",
                schema: "cm",
                table: "ChangeNarrativeVersion");

            migrationBuilder.RenameColumn(
                name: "OpenQuestionsJson",
                schema: "cm",
                table: "ChangeNarrativeVersion",
                newName: "Constraints");

            migrationBuilder.RenameColumn(
                name: "ConstraintsJson",
                schema: "cm",
                table: "ChangeNarrativeVersion",
                newName: "Assumptions");

            migrationBuilder.AddColumn<string>(
                name: "OutcomeSummary",
                schema: "cm",
                table: "ChangeNarrativeVersion",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ScopeSummary",
                schema: "cm",
                table: "ChangeNarrativeVersion",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TargetBehaviorSummary",
                schema: "cm",
                table: "ChangeNarrativeVersion",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.UpdateData(
                schema: "ref",
                table: "ChangeNarrativeStatusType",
                keyColumn: "TypeId",
                keyValue: (short)3,
                column: "SortOrder",
                value: (short)3);

            migrationBuilder.UpdateData(
                schema: "ref",
                table: "ChangeNarrativeStatusType",
                keyColumn: "TypeId",
                keyValue: (short)4,
                column: "SortOrder",
                value: (short)4);

            migrationBuilder.UpdateData(
                schema: "ref",
                table: "InformationConfidenceType",
                keyColumn: "TypeId",
                keyValue: (short)1,
                column: "SortOrder",
                value: (short)1);

            migrationBuilder.InsertData(
                schema: "ref",
                table: "InformationConfidenceType",
                columns: new[] { "TypeId", "Code", "CreatedAtUtc", "Description", "IsActive", "IsSystem", "Name", "SortOrder" },
                values: new object[,]
                {
                    { (short)2, "VALIDATED", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Cross-checked against at least one evidence source.", true, true, "Validated", (short)2 },
                    { (short)3, "CONFIRMED", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Confirmed by sponsor/stakeholder sign-off.", true, true, "Confirmed", (short)3 }
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_ChangeNarrativeVersion_Assumptions_Json",
                schema: "cm",
                table: "ChangeNarrativeVersion",
                sql: "[Assumptions] IS NULL OR ISJSON([Assumptions]) = 1 OR LEN(TRIM([Assumptions])) > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ChangeNarrativeVersion_Constraints_Json",
                schema: "cm",
                table: "ChangeNarrativeVersion",
                sql: "[Constraints] IS NULL OR ISJSON([Constraints]) = 1 OR LEN(TRIM([Constraints])) > 0");
        }
    }
}
