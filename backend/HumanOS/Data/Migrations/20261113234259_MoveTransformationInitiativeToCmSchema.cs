using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class MoveTransformationInitiativeToCmSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "cm");

            migrationBuilder.RenameTable(
                name: "TransformationInitiative",
                schema: "dbo",
                newName: "TransformationInitiative",
                newSchema: "cm");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "TransformationInitiative",
                schema: "cm",
                newName: "TransformationInitiative",
                newSchema: "dbo");
        }
    }
}
