using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddGapRestructureAppliedTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "GapRestructureAppliedAtUtc",
                schema: "dbo",
                table: "ProcessDocument",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "GapRestructureAppliedGapAnalysisActionItemId",
                schema: "dbo",
                table: "ProcessDocument",
                type: "uniqueidentifier",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "GapRestructureAppliedAtUtc",
                schema: "dbo",
                table: "ProcessDocument");

            migrationBuilder.DropColumn(
                name: "GapRestructureAppliedGapAnalysisActionItemId",
                schema: "dbo",
                table: "ProcessDocument");
        }
    }
}
