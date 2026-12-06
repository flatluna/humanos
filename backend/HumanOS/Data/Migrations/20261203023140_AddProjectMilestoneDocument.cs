using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProjectMilestoneDocument : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DocumentContentType",
                schema: "cm",
                table: "ProjectMilestone",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DocumentFileName",
                schema: "cm",
                table: "ProjectMilestone",
                type: "nvarchar(260)",
                maxLength: 260,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DocumentStoragePath",
                schema: "cm",
                table: "ProjectMilestone",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DocumentUploadedAtUtc",
                schema: "cm",
                table: "ProjectMilestone",
                type: "datetime2(7)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DocumentUploadedByPersonId",
                schema: "cm",
                table: "ProjectMilestone",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProjectMilestone_DocumentUploadedByPersonId",
                schema: "cm",
                table: "ProjectMilestone",
                column: "DocumentUploadedByPersonId");

            migrationBuilder.AddForeignKey(
                name: "FK_ProjectMilestone_DocumentUploadedByPerson",
                schema: "cm",
                table: "ProjectMilestone",
                column: "DocumentUploadedByPersonId",
                principalSchema: "dbo",
                principalTable: "Person",
                principalColumn: "PersonId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProjectMilestone_DocumentUploadedByPerson",
                schema: "cm",
                table: "ProjectMilestone");

            migrationBuilder.DropIndex(
                name: "IX_ProjectMilestone_DocumentUploadedByPersonId",
                schema: "cm",
                table: "ProjectMilestone");

            migrationBuilder.DropColumn(
                name: "DocumentContentType",
                schema: "cm",
                table: "ProjectMilestone");

            migrationBuilder.DropColumn(
                name: "DocumentFileName",
                schema: "cm",
                table: "ProjectMilestone");

            migrationBuilder.DropColumn(
                name: "DocumentStoragePath",
                schema: "cm",
                table: "ProjectMilestone");

            migrationBuilder.DropColumn(
                name: "DocumentUploadedAtUtc",
                schema: "cm",
                table: "ProjectMilestone");

            migrationBuilder.DropColumn(
                name: "DocumentUploadedByPersonId",
                schema: "cm",
                table: "ProjectMilestone");
        }
    }
}
