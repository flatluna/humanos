using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddOutcomeMetricRelatedChangeImpact : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "RelatedChangeImpactId",
                schema: "cm",
                table: "OutcomeMetric",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_OutcomeMetric_RelatedChangeImpactId",
                schema: "cm",
                table: "OutcomeMetric",
                column: "RelatedChangeImpactId");

            migrationBuilder.AddForeignKey(
                name: "FK_OutcomeMetric_RelatedChangeImpact",
                schema: "cm",
                table: "OutcomeMetric",
                column: "RelatedChangeImpactId",
                principalSchema: "cm",
                principalTable: "ChangeImpact",
                principalColumn: "ChangeImpactId",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_OutcomeMetric_RelatedChangeImpact",
                schema: "cm",
                table: "OutcomeMetric");

            migrationBuilder.DropIndex(
                name: "IX_OutcomeMetric_RelatedChangeImpactId",
                schema: "cm",
                table: "OutcomeMetric");

            migrationBuilder.DropColumn(
                name: "RelatedChangeImpactId",
                schema: "cm",
                table: "OutcomeMetric");
        }
    }
}
