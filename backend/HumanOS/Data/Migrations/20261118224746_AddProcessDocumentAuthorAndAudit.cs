using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProcessDocumentAuthorAndAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AuthorPersonId",
                schema: "dbo",
                table: "ProcessDocument",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedByPersonId",
                schema: "dbo",
                table: "ProcessDocument",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DocumentType",
                schema: "dbo",
                table: "ProcessDocument",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "BusinessProcess");

            migrationBuilder.CreateIndex(
                name: "IX_ProcessDocument_AuthorPersonId",
                schema: "dbo",
                table: "ProcessDocument",
                column: "AuthorPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ProcessDocument_CreatedByPersonId",
                schema: "dbo",
                table: "ProcessDocument",
                column: "CreatedByPersonId");

            migrationBuilder.AddForeignKey(
                name: "FK_ProcessDocument_Person_AuthorPersonId",
                schema: "dbo",
                table: "ProcessDocument",
                column: "AuthorPersonId",
                principalSchema: "dbo",
                principalTable: "Person",
                principalColumn: "PersonId");

            migrationBuilder.AddForeignKey(
                name: "FK_ProcessDocument_Person_CreatedByPersonId",
                schema: "dbo",
                table: "ProcessDocument",
                column: "CreatedByPersonId",
                principalSchema: "dbo",
                principalTable: "Person",
                principalColumn: "PersonId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProcessDocument_Person_AuthorPersonId",
                schema: "dbo",
                table: "ProcessDocument");

            migrationBuilder.DropForeignKey(
                name: "FK_ProcessDocument_Person_CreatedByPersonId",
                schema: "dbo",
                table: "ProcessDocument");

            migrationBuilder.DropIndex(
                name: "IX_ProcessDocument_AuthorPersonId",
                schema: "dbo",
                table: "ProcessDocument");

            migrationBuilder.DropIndex(
                name: "IX_ProcessDocument_CreatedByPersonId",
                schema: "dbo",
                table: "ProcessDocument");

            migrationBuilder.DropColumn(
                name: "AuthorPersonId",
                schema: "dbo",
                table: "ProcessDocument");

            migrationBuilder.DropColumn(
                name: "CreatedByPersonId",
                schema: "dbo",
                table: "ProcessDocument");

            migrationBuilder.DropColumn(
                name: "DocumentType",
                schema: "dbo",
                table: "ProcessDocument");
        }
    }
}
