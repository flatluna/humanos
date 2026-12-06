using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddOutcomeMetricCategoryAndAdoptionFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AdoptionDimensionCode",
                schema: "cm",
                table: "OutcomeMetric",
                type: "varchar(20)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CategoryCode",
                schema: "cm",
                table: "OutcomeMetric",
                type: "varchar(20)",
                nullable: false,
                defaultValue: "BUSINESS");

            migrationBuilder.AddColumn<string>(
                name: "MeasurementTiming",
                schema: "cm",
                table: "OutcomeMetric",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_OutcomeMetric_AdoptionDimensionCode_Allowed",
                schema: "cm",
                table: "OutcomeMetric",
                sql: "[AdoptionDimensionCode] IS NULL OR [AdoptionDimensionCode] IN ('SPEED', 'UTILIZATION', 'PROFICIENCY')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_OutcomeMetric_CategoryCode_Allowed",
                schema: "cm",
                table: "OutcomeMetric",
                sql: "[CategoryCode] IN ('BUSINESS', 'ADOPTION')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_OutcomeMetric_AdoptionDimensionCode_Allowed",
                schema: "cm",
                table: "OutcomeMetric");

            migrationBuilder.DropCheckConstraint(
                name: "CK_OutcomeMetric_CategoryCode_Allowed",
                schema: "cm",
                table: "OutcomeMetric");

            migrationBuilder.DropColumn(
                name: "AdoptionDimensionCode",
                schema: "cm",
                table: "OutcomeMetric");

            migrationBuilder.DropColumn(
                name: "CategoryCode",
                schema: "cm",
                table: "OutcomeMetric");

            migrationBuilder.DropColumn(
                name: "MeasurementTiming",
                schema: "cm",
                table: "OutcomeMetric");
        }
    }
}
