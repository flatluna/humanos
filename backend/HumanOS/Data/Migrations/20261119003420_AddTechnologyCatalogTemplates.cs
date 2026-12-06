using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddTechnologyCatalogTemplates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TechnologyCatalogTemplate",
                schema: "dbo",
                columns: table => new
                {
                    TechnologyCatalogTemplateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "Other"),
                    Vendor = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Industry = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsVerified = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyCatalogTemplate", x => x.TechnologyCatalogTemplateId);
                });

            migrationBuilder.CreateTable(
                name: "TechnologyCatalogTemplateModule",
                schema: "dbo",
                columns: table => new
                {
                    TechnologyCatalogTemplateModuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TechnologyCatalogTemplateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyCatalogTemplateModule", x => x.TechnologyCatalogTemplateModuleId);
                    table.ForeignKey(
                        name: "FK_TechnologyCatalogTemplateModule_TechnologyCatalogTemplate_TechnologyCatalogTemplateId",
                        column: x => x.TechnologyCatalogTemplateId,
                        principalSchema: "dbo",
                        principalTable: "TechnologyCatalogTemplate",
                        principalColumn: "TechnologyCatalogTemplateId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyCatalogTemplate_Name",
                schema: "dbo",
                table: "TechnologyCatalogTemplate",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyCatalogTemplateModule_TechnologyCatalogTemplateId",
                schema: "dbo",
                table: "TechnologyCatalogTemplateModule",
                column: "TechnologyCatalogTemplateId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TechnologyCatalogTemplateModule",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "TechnologyCatalogTemplate",
                schema: "dbo");
        }
    }
}
