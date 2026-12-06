using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddOutcomeMetricOwnerSplitAndGuardrailRange : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "GuardrailMaxValue",
                schema: "cm",
                table: "OutcomeMetric",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GuardrailMinValue",
                schema: "cm",
                table: "OutcomeMetric",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MetricOwnerPersonId",
                schema: "cm",
                table: "OutcomeMetric",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ValidationOwnerPersonId",
                schema: "cm",
                table: "OutcomeMetric",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_OutcomeMetric_MetricOwnerPersonId",
                schema: "cm",
                table: "OutcomeMetric",
                column: "MetricOwnerPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_OutcomeMetric_ValidationOwnerPersonId",
                schema: "cm",
                table: "OutcomeMetric",
                column: "ValidationOwnerPersonId");

            migrationBuilder.AddForeignKey(
                name: "FK_OutcomeMetric_MetricOwnerPerson",
                schema: "cm",
                table: "OutcomeMetric",
                column: "MetricOwnerPersonId",
                principalSchema: "dbo",
                principalTable: "Person",
                principalColumn: "PersonId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_OutcomeMetric_ValidationOwnerPerson",
                schema: "cm",
                table: "OutcomeMetric",
                column: "ValidationOwnerPersonId",
                principalSchema: "dbo",
                principalTable: "Person",
                principalColumn: "PersonId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_OutcomeMetric_MetricOwnerPerson",
                schema: "cm",
                table: "OutcomeMetric");

            migrationBuilder.DropForeignKey(
                name: "FK_OutcomeMetric_ValidationOwnerPerson",
                schema: "cm",
                table: "OutcomeMetric");

            migrationBuilder.DropIndex(
                name: "IX_OutcomeMetric_MetricOwnerPersonId",
                schema: "cm",
                table: "OutcomeMetric");

            migrationBuilder.DropIndex(
                name: "IX_OutcomeMetric_ValidationOwnerPersonId",
                schema: "cm",
                table: "OutcomeMetric");

            migrationBuilder.DropColumn(
                name: "GuardrailMaxValue",
                schema: "cm",
                table: "OutcomeMetric");

            migrationBuilder.DropColumn(
                name: "GuardrailMinValue",
                schema: "cm",
                table: "OutcomeMetric");

            migrationBuilder.DropColumn(
                name: "MetricOwnerPersonId",
                schema: "cm",
                table: "OutcomeMetric");

            migrationBuilder.DropColumn(
                name: "ValidationOwnerPersonId",
                schema: "cm",
                table: "OutcomeMetric");
        }
    }
}
