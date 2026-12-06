using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProjectActionItemExecutionAndApproval : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ApprovalNotes",
                schema: "cm",
                table: "ProjectActionItem",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ApprovedAtUtc",
                schema: "cm",
                table: "ProjectActionItem",
                type: "datetime2(7)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ApprovedByPersonId",
                schema: "cm",
                table: "ProjectActionItem",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExecutedAtUtc",
                schema: "cm",
                table: "ProjectActionItem",
                type: "datetime2(7)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ExecutedByPersonId",
                schema: "cm",
                table: "ProjectActionItem",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExecutionNotes",
                schema: "cm",
                table: "ProjectActionItem",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProjectActionItem_ApprovedByPersonId",
                schema: "cm",
                table: "ProjectActionItem",
                column: "ApprovedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectActionItem_ExecutedByPersonId",
                schema: "cm",
                table: "ProjectActionItem",
                column: "ExecutedByPersonId");

            migrationBuilder.AddForeignKey(
                name: "FK_ProjectActionItem_ApprovedByPerson",
                schema: "cm",
                table: "ProjectActionItem",
                column: "ApprovedByPersonId",
                principalSchema: "dbo",
                principalTable: "Person",
                principalColumn: "PersonId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ProjectActionItem_ExecutedByPerson",
                schema: "cm",
                table: "ProjectActionItem",
                column: "ExecutedByPersonId",
                principalSchema: "dbo",
                principalTable: "Person",
                principalColumn: "PersonId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProjectActionItem_ApprovedByPerson",
                schema: "cm",
                table: "ProjectActionItem");

            migrationBuilder.DropForeignKey(
                name: "FK_ProjectActionItem_ExecutedByPerson",
                schema: "cm",
                table: "ProjectActionItem");

            migrationBuilder.DropIndex(
                name: "IX_ProjectActionItem_ApprovedByPersonId",
                schema: "cm",
                table: "ProjectActionItem");

            migrationBuilder.DropIndex(
                name: "IX_ProjectActionItem_ExecutedByPersonId",
                schema: "cm",
                table: "ProjectActionItem");

            migrationBuilder.DropColumn(
                name: "ApprovalNotes",
                schema: "cm",
                table: "ProjectActionItem");

            migrationBuilder.DropColumn(
                name: "ApprovedAtUtc",
                schema: "cm",
                table: "ProjectActionItem");

            migrationBuilder.DropColumn(
                name: "ApprovedByPersonId",
                schema: "cm",
                table: "ProjectActionItem");

            migrationBuilder.DropColumn(
                name: "ExecutedAtUtc",
                schema: "cm",
                table: "ProjectActionItem");

            migrationBuilder.DropColumn(
                name: "ExecutedByPersonId",
                schema: "cm",
                table: "ProjectActionItem");

            migrationBuilder.DropColumn(
                name: "ExecutionNotes",
                schema: "cm",
                table: "ProjectActionItem");
        }
    }
}
