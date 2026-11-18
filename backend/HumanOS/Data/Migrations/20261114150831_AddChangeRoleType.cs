using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddChangeRoleType : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<short>(
                name: "ContributorRoleTypeId",
                schema: "cm",
                table: "TargetBehavior",
                type: "smallint",
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "ContributorRoleTypeId",
                schema: "evidence",
                table: "EvidenceItem",
                type: "smallint",
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "ContributorRoleTypeId",
                schema: "cm",
                table: "ChangeScope",
                type: "smallint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ChangeRoleType",
                schema: "ref",
                columns: table => new
                {
                    TypeId = table.Column<short>(type: "smallint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SortOrder = table.Column<short>(type: "smallint", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    IsSystem = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChangeRoleType", x => x.TypeId);
                    table.CheckConstraint("CK_ChangeRoleType_Code_NotEmpty", "LEN(TRIM([Code])) > 0");
                    table.CheckConstraint("CK_ChangeRoleType_SortOrder_Positive", "[SortOrder] > 0");
                });

            migrationBuilder.InsertData(
                schema: "ref",
                table: "ChangeRoleType",
                columns: new[] { "TypeId", "Code", "CreatedAtUtc", "Description", "IsActive", "IsSystem", "Name", "SortOrder" },
                values: new object[,]
                {
                    { (short)1, "EXECUTIVE_SPONSOR", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Owns the mandate and removes organizational barriers.", true, true, "Executive Sponsor", (short)1 },
                    { (short)2, "TRANSFORMATION_LEAD", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Coordinates the change day to day.", true, true, "Transformation Lead", (short)2 },
                    { (short)3, "PROCESS_OWNER_SME", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Defines and validates the target process or behavior.", true, true, "Process Owner / SME", (short)3 },
                    { (short)4, "MANAGER", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Owns adoption within a team; receives instructions, never raw metrics.", true, true, "Manager", (short)4 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_TargetBehavior_ContributorRoleTypeId",
                schema: "cm",
                table: "TargetBehavior",
                column: "ContributorRoleTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_EvidenceItem_ContributorRoleTypeId",
                schema: "evidence",
                table: "EvidenceItem",
                column: "ContributorRoleTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeScope_ContributorRoleTypeId",
                schema: "cm",
                table: "ChangeScope",
                column: "ContributorRoleTypeId");

            migrationBuilder.CreateIndex(
                name: "UX_ChangeRoleType_Code",
                schema: "ref",
                table: "ChangeRoleType",
                column: "Code",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_ChangeScope_ContributorRoleType",
                schema: "cm",
                table: "ChangeScope",
                column: "ContributorRoleTypeId",
                principalSchema: "ref",
                principalTable: "ChangeRoleType",
                principalColumn: "TypeId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_EvidenceItem_ContributorRoleType",
                schema: "evidence",
                table: "EvidenceItem",
                column: "ContributorRoleTypeId",
                principalSchema: "ref",
                principalTable: "ChangeRoleType",
                principalColumn: "TypeId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TargetBehavior_ContributorRoleType",
                schema: "cm",
                table: "TargetBehavior",
                column: "ContributorRoleTypeId",
                principalSchema: "ref",
                principalTable: "ChangeRoleType",
                principalColumn: "TypeId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ChangeScope_ContributorRoleType",
                schema: "cm",
                table: "ChangeScope");

            migrationBuilder.DropForeignKey(
                name: "FK_EvidenceItem_ContributorRoleType",
                schema: "evidence",
                table: "EvidenceItem");

            migrationBuilder.DropForeignKey(
                name: "FK_TargetBehavior_ContributorRoleType",
                schema: "cm",
                table: "TargetBehavior");

            migrationBuilder.DropTable(
                name: "ChangeRoleType",
                schema: "ref");

            migrationBuilder.DropIndex(
                name: "IX_TargetBehavior_ContributorRoleTypeId",
                schema: "cm",
                table: "TargetBehavior");

            migrationBuilder.DropIndex(
                name: "IX_EvidenceItem_ContributorRoleTypeId",
                schema: "evidence",
                table: "EvidenceItem");

            migrationBuilder.DropIndex(
                name: "IX_ChangeScope_ContributorRoleTypeId",
                schema: "cm",
                table: "ChangeScope");

            migrationBuilder.DropColumn(
                name: "ContributorRoleTypeId",
                schema: "cm",
                table: "TargetBehavior");

            migrationBuilder.DropColumn(
                name: "ContributorRoleTypeId",
                schema: "evidence",
                table: "EvidenceItem");

            migrationBuilder.DropColumn(
                name: "ContributorRoleTypeId",
                schema: "cm",
                table: "ChangeScope");
        }
    }
}
