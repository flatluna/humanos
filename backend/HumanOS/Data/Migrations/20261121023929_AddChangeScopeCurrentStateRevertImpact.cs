using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddChangeScopeCurrentStateRevertImpact : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CurrentStateStatement",
                schema: "cm",
                table: "ChangeImpact");

            migrationBuilder.DropColumn(
                name: "FutureStateStatement",
                schema: "cm",
                table: "ChangeImpact");

            migrationBuilder.AddColumn<string>(
                name: "CurrentStateStatement",
                schema: "cm",
                table: "ChangeScope",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CurrentStateStatement",
                schema: "cm",
                table: "ChangeScope");

            migrationBuilder.AddColumn<string>(
                name: "CurrentStateStatement",
                schema: "cm",
                table: "ChangeImpact",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FutureStateStatement",
                schema: "cm",
                table: "ChangeImpact",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);
        }
    }
}
