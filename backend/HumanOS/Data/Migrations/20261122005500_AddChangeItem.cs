using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddChangeItem : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ChangeItem",
                schema: "cm",
                columns: table => new
                {
                    ChangeItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NarrativeVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChangeTypeCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ReasonStatement = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    StatusCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "DRAFT"),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CorrelationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChangeItem", x => x.ChangeItemId);
                    table.CheckConstraint("CK_ChangeItem_DeletedState", "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
                    table.CheckConstraint("CK_ChangeItem_ReasonStatement_NotEmpty", "LEN(TRIM([ReasonStatement])) > 0");
                    table.CheckConstraint("CK_ChangeItem_Title_NotEmpty", "LEN(TRIM([Title])) > 0");
                    table.ForeignKey(
                        name: "FK_ChangeItem_CreatedByPerson",
                        column: x => x.CreatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeItem_DeletedByPerson",
                        column: x => x.DeletedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeItem_NarrativeVersion",
                        column: x => x.NarrativeVersionId,
                        principalSchema: "cm",
                        principalTable: "ChangeNarrativeVersion",
                        principalColumn: "ChangeNarrativeVersionId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeItem_UpdatedByPerson",
                        column: x => x.UpdatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ChangeItem_ChangeTypeCode",
                schema: "cm",
                table: "ChangeItem",
                column: "ChangeTypeCode");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeItem_CreatedByPersonId",
                schema: "cm",
                table: "ChangeItem",
                column: "CreatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeItem_DeletedByPersonId",
                schema: "cm",
                table: "ChangeItem",
                column: "DeletedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeItem_NarrativeVersionId",
                schema: "cm",
                table: "ChangeItem",
                column: "NarrativeVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeItem_StatusCode",
                schema: "cm",
                table: "ChangeItem",
                column: "StatusCode");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeItem_TenantId",
                schema: "cm",
                table: "ChangeItem",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeItem_UpdatedByPersonId",
                schema: "cm",
                table: "ChangeItem",
                column: "UpdatedByPersonId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ChangeItem",
                schema: "cm");
        }
    }
}
