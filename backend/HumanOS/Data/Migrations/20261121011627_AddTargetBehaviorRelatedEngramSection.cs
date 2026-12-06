using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddTargetBehaviorRelatedEngramSection : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "RelatedEngramSectionId",
                schema: "cm",
                table: "TargetBehavior",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_TargetBehavior_RelatedEngramSectionId",
                schema: "cm",
                table: "TargetBehavior",
                column: "RelatedEngramSectionId");

            migrationBuilder.AddForeignKey(
                name: "FK_TargetBehavior_RelatedEngramSection",
                schema: "cm",
                table: "TargetBehavior",
                column: "RelatedEngramSectionId",
                principalSchema: "dbo",
                principalTable: "StructuredLearningDocumentSection",
                principalColumn: "StructuredLearningDocumentSectionId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TargetBehavior_RelatedEngramSection",
                schema: "cm",
                table: "TargetBehavior");

            migrationBuilder.DropIndex(
                name: "IX_TargetBehavior_RelatedEngramSectionId",
                schema: "cm",
                table: "TargetBehavior");

            migrationBuilder.DropColumn(
                name: "RelatedEngramSectionId",
                schema: "cm",
                table: "TargetBehavior");
        }
    }
}
