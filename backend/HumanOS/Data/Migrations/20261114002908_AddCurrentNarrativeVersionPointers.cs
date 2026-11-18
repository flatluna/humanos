using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCurrentNarrativeVersionPointers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CurrentApprovedNarrativeVersionId",
                schema: "cm",
                table: "TransformationInitiative",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CurrentDraftNarrativeVersionId",
                schema: "cm",
                table: "TransformationInitiative",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_TransformationInitiative_CurrentApprovedNarrativeVersionId",
                schema: "cm",
                table: "TransformationInitiative",
                column: "CurrentApprovedNarrativeVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_TransformationInitiative_CurrentDraftNarrativeVersionId",
                schema: "cm",
                table: "TransformationInitiative",
                column: "CurrentDraftNarrativeVersionId");

            migrationBuilder.AddForeignKey(
                name: "FK_TransformationInitiative_CurrentApprovedNarrativeVersion",
                schema: "cm",
                table: "TransformationInitiative",
                column: "CurrentApprovedNarrativeVersionId",
                principalSchema: "cm",
                principalTable: "ChangeNarrativeVersion",
                principalColumn: "ChangeNarrativeVersionId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TransformationInitiative_CurrentDraftNarrativeVersion",
                schema: "cm",
                table: "TransformationInitiative",
                column: "CurrentDraftNarrativeVersionId",
                principalSchema: "cm",
                principalTable: "ChangeNarrativeVersion",
                principalColumn: "ChangeNarrativeVersionId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TransformationInitiative_CurrentApprovedNarrativeVersion",
                schema: "cm",
                table: "TransformationInitiative");

            migrationBuilder.DropForeignKey(
                name: "FK_TransformationInitiative_CurrentDraftNarrativeVersion",
                schema: "cm",
                table: "TransformationInitiative");

            migrationBuilder.DropIndex(
                name: "IX_TransformationInitiative_CurrentApprovedNarrativeVersionId",
                schema: "cm",
                table: "TransformationInitiative");

            migrationBuilder.DropIndex(
                name: "IX_TransformationInitiative_CurrentDraftNarrativeVersionId",
                schema: "cm",
                table: "TransformationInitiative");

            migrationBuilder.DropColumn(
                name: "CurrentApprovedNarrativeVersionId",
                schema: "cm",
                table: "TransformationInitiative");

            migrationBuilder.DropColumn(
                name: "CurrentDraftNarrativeVersionId",
                schema: "cm",
                table: "TransformationInitiative");
        }
    }
}
