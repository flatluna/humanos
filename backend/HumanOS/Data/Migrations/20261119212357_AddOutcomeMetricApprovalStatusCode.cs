using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddOutcomeMetricApprovalStatusCode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ApprovalStatusCode",
                schema: "cm",
                table: "OutcomeMetric",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "DRAFT");

            migrationBuilder.AddCheckConstraint(
                name: "CK_OutcomeMetric_ApprovalStatusCode_Allowed",
                schema: "cm",
                table: "OutcomeMetric",
                sql: "[ApprovalStatusCode] IN ('DRAFT', 'APPROVED')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_OutcomeMetric_ApprovalStatusCode_Allowed",
                schema: "cm",
                table: "OutcomeMetric");

            migrationBuilder.DropColumn(
                name: "ApprovalStatusCode",
                schema: "cm",
                table: "OutcomeMetric");
        }
    }
}
