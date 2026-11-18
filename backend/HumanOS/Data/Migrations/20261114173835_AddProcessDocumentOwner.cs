using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProcessDocumentOwner : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "OwnerPersonId",
                schema: "dbo",
                table: "ProcessDocument",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProcessDocument_OwnerPersonId",
                schema: "dbo",
                table: "ProcessDocument",
                column: "OwnerPersonId");

            migrationBuilder.AddForeignKey(
                name: "FK_ProcessDocument_Person_OwnerPersonId",
                schema: "dbo",
                table: "ProcessDocument",
                column: "OwnerPersonId",
                principalSchema: "dbo",
                principalTable: "Person",
                principalColumn: "PersonId",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProcessDocument_Person_OwnerPersonId",
                schema: "dbo",
                table: "ProcessDocument");

            migrationBuilder.DropIndex(
                name: "IX_ProcessDocument_OwnerPersonId",
                schema: "dbo",
                table: "ProcessDocument");

            migrationBuilder.DropColumn(
                name: "OwnerPersonId",
                schema: "dbo",
                table: "ProcessDocument");
        }
    }
}
