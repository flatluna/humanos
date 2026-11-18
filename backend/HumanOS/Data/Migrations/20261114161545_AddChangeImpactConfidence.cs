using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddChangeImpactConfidence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ConfidenceLevel",
                schema: "cm",
                table: "ChangeImpact",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReasoningStatement",
                schema: "cm",
                table: "ChangeImpact",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_ChangeImpact_ConfidenceLevel",
                schema: "cm",
                table: "ChangeImpact",
                sql: "[ConfidenceLevel] IS NULL OR [ConfidenceLevel] IN ('HIGH', 'MEDIUM', 'LOW')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ChangeImpact_ConfidenceLevel",
                schema: "cm",
                table: "ChangeImpact");

            migrationBuilder.DropColumn(
                name: "ConfidenceLevel",
                schema: "cm",
                table: "ChangeImpact");

            migrationBuilder.DropColumn(
                name: "ReasoningStatement",
                schema: "cm",
                table: "ChangeImpact");
        }
    }
}
