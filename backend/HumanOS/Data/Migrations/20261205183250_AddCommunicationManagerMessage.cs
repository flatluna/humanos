using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCommunicationManagerMessage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_RoleCommunicationAssignment_ActiveVersion",
                schema: "cm",
                table: "RoleCommunicationAssignment");

            migrationBuilder.AddColumn<string>(
                name: "ManagerMessage",
                schema: "cm",
                table: "RoleCommunicationAssignment",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "UX_RoleCommunicationAssignment_ActiveVersion",
                schema: "cm",
                table: "RoleCommunicationAssignment",
                columns: new[] { "InitiativeId", "PersonId", "RoleId", "RoleCardId", "RoleCardVersion" },
                unique: true,
                filter: "[Status] <> 'Superseded' AND [Status] <> 'Cancelled'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_RoleCommunicationAssignment_ActiveVersion",
                schema: "cm",
                table: "RoleCommunicationAssignment");

            migrationBuilder.DropColumn(
                name: "ManagerMessage",
                schema: "cm",
                table: "RoleCommunicationAssignment");

            migrationBuilder.CreateIndex(
                name: "UX_RoleCommunicationAssignment_ActiveVersion",
                schema: "cm",
                table: "RoleCommunicationAssignment",
                columns: new[] { "InitiativeId", "PersonId", "RoleId", "RoleCardId", "RoleCardVersion" },
                unique: true,
                filter: "[Status] NOT IN ('Superseded','Cancelled')");
        }
    }
}
