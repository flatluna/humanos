using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddChangeDecision : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ChangeDecisionType",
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
                    table.PrimaryKey("PK_ChangeDecisionType", x => x.TypeId);
                    table.CheckConstraint("CK_ChangeDecisionType_Code_NotEmpty", "LEN(TRIM([Code])) > 0");
                    table.CheckConstraint("CK_ChangeDecisionType_SortOrder_Positive", "[SortOrder] > 0");
                });

            migrationBuilder.CreateTable(
                name: "ChangeDecision",
                schema: "cm",
                columns: table => new
                {
                    ChangeDecisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NarrativeVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DecisionTypeId = table.Column<short>(type: "smallint", nullable: false),
                    DecisionMakerTenantUserPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DecisionMakerPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DecisionAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    DecisionReason = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Conditions = table.Column<string>(type: "nvarchar(3000)", maxLength: 3000, nullable: true),
                    ConditionsDueDate = table.Column<DateOnly>(type: "date", nullable: true),
                    SupersedesDecisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CorrelationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWID()"),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeletedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    DeletedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChangeDecision", x => x.ChangeDecisionId);
                    table.CheckConstraint("CK_ChangeDecision_Conditions_RequiredForConditionalApprove", "[DecisionTypeId] <> 2 OR ([Conditions] IS NOT NULL AND LEN(TRIM([Conditions])) > 0)");
                    table.CheckConstraint("CK_ChangeDecision_DecisionReason_NotEmpty", "LEN(TRIM([DecisionReason])) > 0");
                    table.CheckConstraint("CK_ChangeDecision_DeletedState", "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_ChangeDecision_CreatedByPerson",
                        column: x => x.CreatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeDecision_DecisionMakerPerson",
                        column: x => x.DecisionMakerPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeDecision_DecisionMakerTenantUserPerson",
                        column: x => x.DecisionMakerTenantUserPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeDecision_DecisionType",
                        column: x => x.DecisionTypeId,
                        principalSchema: "ref",
                        principalTable: "ChangeDecisionType",
                        principalColumn: "TypeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeDecision_DeletedByPerson",
                        column: x => x.DeletedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeDecision_NarrativeVersion",
                        column: x => x.NarrativeVersionId,
                        principalSchema: "cm",
                        principalTable: "ChangeNarrativeVersion",
                        principalColumn: "ChangeNarrativeVersionId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeDecision_SupersedesDecision",
                        column: x => x.SupersedesDecisionId,
                        principalSchema: "cm",
                        principalTable: "ChangeDecision",
                        principalColumn: "ChangeDecisionId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeDecision_UpdatedByPerson",
                        column: x => x.UpdatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "ref",
                table: "ChangeDecisionType",
                columns: new[] { "TypeId", "Code", "CreatedAtUtc", "Description", "IsActive", "IsSystem", "Name", "SortOrder" },
                values: new object[,]
                {
                    { (short)1, "APPROVE", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "The narrative version is approved as reviewed.", true, true, "Approve", (short)1 },
                    { (short)2, "CONDITIONALLY_APPROVE", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Approved pending specific conditions being met.", true, true, "Conditionally Approve", (short)2 },
                    { (short)3, "RETURN", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Returned to the owner for rework before re-review.", true, true, "Return", (short)3 },
                    { (short)4, "REJECT", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "The narrative version is rejected.", true, true, "Reject", (short)4 },
                    { (short)5, "PLACE_ON_HOLD", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Review is paused pending external factors.", true, true, "Place On Hold", (short)5 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_ChangeDecision_CreatedByPersonId",
                schema: "cm",
                table: "ChangeDecision",
                column: "CreatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeDecision_DecisionMakerPersonId",
                schema: "cm",
                table: "ChangeDecision",
                column: "DecisionMakerPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeDecision_DecisionMakerTenantUserPersonId",
                schema: "cm",
                table: "ChangeDecision",
                column: "DecisionMakerTenantUserPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeDecision_DecisionTypeId",
                schema: "cm",
                table: "ChangeDecision",
                column: "DecisionTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeDecision_DeletedByPersonId",
                schema: "cm",
                table: "ChangeDecision",
                column: "DeletedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeDecision_NarrativeVersionId",
                schema: "cm",
                table: "ChangeDecision",
                column: "NarrativeVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeDecision_SupersedesDecisionId",
                schema: "cm",
                table: "ChangeDecision",
                column: "SupersedesDecisionId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeDecision_TenantId",
                schema: "cm",
                table: "ChangeDecision",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeDecision_UpdatedByPersonId",
                schema: "cm",
                table: "ChangeDecision",
                column: "UpdatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "UX_ChangeDecisionType_Code",
                schema: "ref",
                table: "ChangeDecisionType",
                column: "Code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ChangeDecision",
                schema: "cm");

            migrationBuilder.DropTable(
                name: "ChangeDecisionType",
                schema: "ref");
        }
    }
}
