using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddStructuredLearningFichaTecnicaPersistence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "FichaTecnicaGeneratedAtUtc",
                schema: "dbo",
                table: "StructuredLearningDocument",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FichaTecnicaInputsJson",
                schema: "dbo",
                table: "StructuredLearningDocument",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FichaTecnicaMarkdown",
                schema: "dbo",
                table: "StructuredLearningDocument",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FichaTecnicaGeneratedAtUtc",
                schema: "dbo",
                table: "StructuredLearningDocument");

            migrationBuilder.DropColumn(
                name: "FichaTecnicaInputsJson",
                schema: "dbo",
                table: "StructuredLearningDocument");

            migrationBuilder.DropColumn(
                name: "FichaTecnicaMarkdown",
                schema: "dbo",
                table: "StructuredLearningDocument");
        }
    }
}
