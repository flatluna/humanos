using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class FixRefTableSeedGaps : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                schema: "ref",
                table: "ChangeDecisionType",
                keyColumn: "TypeId",
                keyValue: (short)3,
                columns: new[] { "Code", "Name" },
                values: new object[] { "RETURN_FOR_CHANGES", "Return For Changes" });

            migrationBuilder.InsertData(
                schema: "ref",
                table: "EvidenceType",
                columns: new[] { "TypeId", "Code", "CreatedAtUtc", "Description", "IsActive", "IsSystem", "Name", "SortOrder" },
                values: new object[] { (short)8, "OTHER", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "An evidence artifact not covered by the other categories.", true, true, "Other", (short)8 });

            migrationBuilder.InsertData(
                schema: "ref",
                table: "ScopeType",
                columns: new[] { "TypeId", "Code", "CreatedAtUtc", "Description", "IsActive", "IsSystem", "Name", "SortOrder" },
                values: new object[] { (short)9, "OTHER", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "A scope element not covered by the other categories.", true, true, "Other", (short)9 });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "ref",
                table: "EvidenceType",
                keyColumn: "TypeId",
                keyValue: (short)8);

            migrationBuilder.DeleteData(
                schema: "ref",
                table: "ScopeType",
                keyColumn: "TypeId",
                keyValue: (short)9);

            migrationBuilder.UpdateData(
                schema: "ref",
                table: "ChangeDecisionType",
                keyColumn: "TypeId",
                keyValue: (short)3,
                columns: new[] { "Code", "Name" },
                values: new object[] { "RETURN", "Return" });
        }
    }
}
