using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class FilterRoleCardUniqueIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_RoleCard_NarrativeVersion_JobRole",
                schema: "dbo",
                table: "RoleCard");

            migrationBuilder.CreateIndex(
                name: "UX_RoleCard_NarrativeVersion_JobRole",
                schema: "dbo",
                table: "RoleCard",
                columns: new[] { "NarrativeVersionId", "JobRoleId" },
                unique: true,
                filter: "[IsDeleted] = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_RoleCard_NarrativeVersion_JobRole",
                schema: "dbo",
                table: "RoleCard");

            migrationBuilder.CreateIndex(
                name: "UX_RoleCard_NarrativeVersion_JobRole",
                schema: "dbo",
                table: "RoleCard",
                columns: new[] { "NarrativeVersionId", "JobRoleId" },
                unique: true);
        }
    }
}
