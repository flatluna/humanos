using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProcessEngramLinkage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsStaleAfterProcessUpdate",
                schema: "dbo",
                table: "StructuredLearningDocumentSection",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "SourceProcessChapterId",
                schema: "dbo",
                table: "StructuredLearningDocumentSection",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SourceProcessDocumentId",
                schema: "dbo",
                table: "StructuredLearningDocumentSection",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SourceProcessStepId",
                schema: "dbo",
                table: "StructuredLearningDocumentSection",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "StudioDocumentId",
                schema: "dbo",
                table: "ProcessDocument",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_StructuredLearningDocumentSection_SourceProcessChapterId",
                schema: "dbo",
                table: "StructuredLearningDocumentSection",
                column: "SourceProcessChapterId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StructuredLearningDocumentSection_SourceProcessChapterId",
                schema: "dbo",
                table: "StructuredLearningDocumentSection");

            migrationBuilder.DropColumn(
                name: "IsStaleAfterProcessUpdate",
                schema: "dbo",
                table: "StructuredLearningDocumentSection");

            migrationBuilder.DropColumn(
                name: "SourceProcessChapterId",
                schema: "dbo",
                table: "StructuredLearningDocumentSection");

            migrationBuilder.DropColumn(
                name: "SourceProcessDocumentId",
                schema: "dbo",
                table: "StructuredLearningDocumentSection");

            migrationBuilder.DropColumn(
                name: "SourceProcessStepId",
                schema: "dbo",
                table: "StructuredLearningDocumentSection");

            migrationBuilder.DropColumn(
                name: "StudioDocumentId",
                schema: "dbo",
                table: "ProcessDocument");
        }
    }
}
