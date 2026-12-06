using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddRoleCardAiDraft : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "AiDraftGeneratedAtUtc",
                schema: "dbo",
                table: "RoleCard",
                type: "datetime2(7)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AiDraftGeneratedByPersonId",
                schema: "dbo",
                table: "RoleCard",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AiDraftJson",
                schema: "dbo",
                table: "RoleCard",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_RoleCard_AiDraftGeneratedByPersonId",
                schema: "dbo",
                table: "RoleCard",
                column: "AiDraftGeneratedByPersonId");

            migrationBuilder.AddForeignKey(
                name: "FK_RoleCard_AiDraftGeneratedByPerson",
                schema: "dbo",
                table: "RoleCard",
                column: "AiDraftGeneratedByPersonId",
                principalSchema: "dbo",
                principalTable: "Person",
                principalColumn: "PersonId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_RoleCard_AiDraftGeneratedByPerson",
                schema: "dbo",
                table: "RoleCard");

            migrationBuilder.DropIndex(
                name: "IX_RoleCard_AiDraftGeneratedByPersonId",
                schema: "dbo",
                table: "RoleCard");

            migrationBuilder.DropColumn(
                name: "AiDraftGeneratedAtUtc",
                schema: "dbo",
                table: "RoleCard");

            migrationBuilder.DropColumn(
                name: "AiDraftGeneratedByPersonId",
                schema: "dbo",
                table: "RoleCard");

            migrationBuilder.DropColumn(
                name: "AiDraftJson",
                schema: "dbo",
                table: "RoleCard");
        }
    }
}
