using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddStructuredLearningChapterDesign : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StructuredLearningChapterDesign",
                schema: "dbo",
                columns: table => new
                {
                    StructuredLearningChapterDesignId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWID()"),
                    StructuredLearningDocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChapterTitle = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    BrandLogoStoragePath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ImageStyleDescription = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StructuredLearningChapterDesign", x => x.StructuredLearningChapterDesignId);
                });

            migrationBuilder.CreateIndex(
                name: "UX_StructuredLearningChapterDesign_Document_Chapter",
                schema: "dbo",
                table: "StructuredLearningChapterDesign",
                columns: new[] { "StructuredLearningDocumentId", "ChapterTitle" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StructuredLearningChapterDesign",
                schema: "dbo");
        }
    }
}
