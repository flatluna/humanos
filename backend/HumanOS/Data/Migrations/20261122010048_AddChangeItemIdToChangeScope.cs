using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddChangeItemIdToChangeScope : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ChangeItemId",
                schema: "cm",
                table: "ChangeScope",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChangeScope_ChangeItemId",
                schema: "cm",
                table: "ChangeScope",
                column: "ChangeItemId");

            migrationBuilder.AddForeignKey(
                name: "FK_ChangeScope_ChangeItem",
                schema: "cm",
                table: "ChangeScope",
                column: "ChangeItemId",
                principalSchema: "cm",
                principalTable: "ChangeItem",
                principalColumn: "ChangeItemId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ChangeScope_ChangeItem",
                schema: "cm",
                table: "ChangeScope");

            migrationBuilder.DropIndex(
                name: "IX_ChangeScope_ChangeItemId",
                schema: "cm",
                table: "ChangeScope");

            migrationBuilder.DropColumn(
                name: "ChangeItemId",
                schema: "cm",
                table: "ChangeScope");
        }
    }
}
