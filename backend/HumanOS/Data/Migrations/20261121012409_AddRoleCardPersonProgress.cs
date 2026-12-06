using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddRoleCardPersonProgress : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RoleCardPersonProgress",
                schema: "dbo",
                columns: table => new
                {
                    RoleCardPersonProgressId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    RoleCardPersonAssignmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TargetBehaviorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "NotStarted"),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoleCardPersonProgress", x => x.RoleCardPersonProgressId);
                    table.CheckConstraint("CK_RoleCardPersonProgress_CompletedAtUtc_Status", "([Status] = 'Completed' AND [CompletedAtUtc] IS NOT NULL) OR ([Status] <> 'Completed' AND [CompletedAtUtc] IS NULL)");
                    table.CheckConstraint("CK_RoleCardPersonProgress_Status", "[Status] IN ('NotStarted', 'InProgress', 'Completed')");
                    table.ForeignKey(
                        name: "FK_RoleCardPersonProgress_RoleCardPersonAssignment",
                        column: x => x.RoleCardPersonAssignmentId,
                        principalSchema: "dbo",
                        principalTable: "RoleCardPersonAssignment",
                        principalColumn: "RoleCardPersonAssignmentId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoleCardPersonProgress_TargetBehavior",
                        column: x => x.TargetBehaviorId,
                        principalSchema: "cm",
                        principalTable: "TargetBehavior",
                        principalColumn: "TargetBehaviorId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RoleCardPersonProgress_TargetBehaviorId",
                schema: "dbo",
                table: "RoleCardPersonProgress",
                column: "TargetBehaviorId");

            migrationBuilder.CreateIndex(
                name: "UX_RoleCardPersonProgress_Assignment_Behavior",
                schema: "dbo",
                table: "RoleCardPersonProgress",
                columns: new[] { "RoleCardPersonAssignmentId", "TargetBehaviorId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RoleCardPersonProgress",
                schema: "dbo");
        }
    }
}
