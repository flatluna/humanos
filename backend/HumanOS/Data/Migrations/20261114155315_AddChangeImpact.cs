using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddChangeImpact : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "RelatedImpactId",
                schema: "cm",
                table: "TargetBehavior",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ImpactType",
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
                    table.PrimaryKey("PK_ImpactType", x => x.TypeId);
                    table.CheckConstraint("CK_ImpactType_Code_NotEmpty", "LEN(TRIM([Code])) > 0");
                    table.CheckConstraint("CK_ImpactType_SortOrder_Positive", "[SortOrder] > 0");
                });

            migrationBuilder.CreateTable(
                name: "ChangeImpact",
                schema: "cm",
                columns: table => new
                {
                    ChangeImpactId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NarrativeVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChangeScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ImpactTypeId = table.Column<short>(type: "smallint", nullable: false),
                    ImpactStatement = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    SourceNarrativeElement = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ContributorRoleTypeId = table.Column<short>(type: "smallint", nullable: true),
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
                    table.PrimaryKey("PK_ChangeImpact", x => x.ChangeImpactId);
                    table.CheckConstraint("CK_ChangeImpact_DeletedState", "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
                    table.CheckConstraint("CK_ChangeImpact_ImpactStatement_NotEmpty", "LEN(TRIM([ImpactStatement])) > 0");
                    table.ForeignKey(
                        name: "FK_ChangeImpact_ChangeScope",
                        column: x => x.ChangeScopeId,
                        principalSchema: "cm",
                        principalTable: "ChangeScope",
                        principalColumn: "ChangeScopeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeImpact_ContributorRoleType",
                        column: x => x.ContributorRoleTypeId,
                        principalSchema: "ref",
                        principalTable: "ChangeRoleType",
                        principalColumn: "TypeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeImpact_CreatedByPerson",
                        column: x => x.CreatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeImpact_DeletedByPerson",
                        column: x => x.DeletedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeImpact_ImpactType",
                        column: x => x.ImpactTypeId,
                        principalSchema: "ref",
                        principalTable: "ImpactType",
                        principalColumn: "TypeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeImpact_NarrativeVersion",
                        column: x => x.NarrativeVersionId,
                        principalSchema: "cm",
                        principalTable: "ChangeNarrativeVersion",
                        principalColumn: "ChangeNarrativeVersionId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeImpact_UpdatedByPerson",
                        column: x => x.UpdatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "ref",
                table: "ImpactType",
                columns: new[] { "TypeId", "Code", "CreatedAtUtc", "Description", "IsActive", "IsSystem", "Name", "SortOrder" },
                values: new object[,]
                {
                    { (short)1, "PROCESS", new DateTime(2026, 11, 14, 0, 0, 0, 0, DateTimeKind.Utc), "The scope element changes how a process is performed.", true, true, "Process", (short)1 },
                    { (short)2, "ROLE", new DateTime(2026, 11, 14, 0, 0, 0, 0, DateTimeKind.Utc), "The scope element changes a role's responsibilities.", true, true, "Role", (short)2 },
                    { (short)3, "CAPABILITY", new DateTime(2026, 11, 14, 0, 0, 0, 0, DateTimeKind.Utc), "The scope element requires a new or different skill/capability.", true, true, "Capability", (short)3 },
                    { (short)4, "TECHNOLOGY", new DateTime(2026, 11, 14, 0, 0, 0, 0, DateTimeKind.Utc), "The scope element changes a system or application.", true, true, "Technology", (short)4 },
                    { (short)5, "POLICY", new DateTime(2026, 11, 14, 0, 0, 0, 0, DateTimeKind.Utc), "The scope element changes a governing policy.", true, true, "Policy", (short)5 },
                    { (short)6, "DEPARTMENT", new DateTime(2026, 11, 14, 0, 0, 0, 0, DateTimeKind.Utc), "The scope element changes a department/unit.", true, true, "Department", (short)6 },
                    { (short)7, "METRIC", new DateTime(2026, 11, 14, 0, 0, 0, 0, DateTimeKind.Utc), "The scope element changes what is measured or how.", true, true, "Metric", (short)7 },
                    { (short)8, "COMMUNICATION", new DateTime(2026, 11, 14, 0, 0, 0, 0, DateTimeKind.Utc), "The scope element requires new/different communication.", true, true, "Communication", (short)8 },
                    { (short)9, "CULTURE", new DateTime(2026, 11, 14, 0, 0, 0, 0, DateTimeKind.Utc), "The scope element affects norms, behaviors, or culture.", true, true, "Culture", (short)9 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_TargetBehavior_RelatedImpactId",
                schema: "cm",
                table: "TargetBehavior",
                column: "RelatedImpactId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeImpact_ChangeScopeId",
                schema: "cm",
                table: "ChangeImpact",
                column: "ChangeScopeId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeImpact_ContributorRoleTypeId",
                schema: "cm",
                table: "ChangeImpact",
                column: "ContributorRoleTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeImpact_CreatedByPersonId",
                schema: "cm",
                table: "ChangeImpact",
                column: "CreatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeImpact_DeletedByPersonId",
                schema: "cm",
                table: "ChangeImpact",
                column: "DeletedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeImpact_ImpactTypeId",
                schema: "cm",
                table: "ChangeImpact",
                column: "ImpactTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeImpact_NarrativeVersionId",
                schema: "cm",
                table: "ChangeImpact",
                column: "NarrativeVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeImpact_TenantId",
                schema: "cm",
                table: "ChangeImpact",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeImpact_UpdatedByPersonId",
                schema: "cm",
                table: "ChangeImpact",
                column: "UpdatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "UX_ImpactType_Code",
                schema: "ref",
                table: "ImpactType",
                column: "Code",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_TargetBehavior_RelatedImpact",
                schema: "cm",
                table: "TargetBehavior",
                column: "RelatedImpactId",
                principalSchema: "cm",
                principalTable: "ChangeImpact",
                principalColumn: "ChangeImpactId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TargetBehavior_RelatedImpact",
                schema: "cm",
                table: "TargetBehavior");

            migrationBuilder.DropTable(
                name: "ChangeImpact",
                schema: "cm");

            migrationBuilder.DropTable(
                name: "ImpactType",
                schema: "ref");

            migrationBuilder.DropIndex(
                name: "IX_TargetBehavior_RelatedImpactId",
                schema: "cm",
                table: "TargetBehavior");

            migrationBuilder.DropColumn(
                name: "RelatedImpactId",
                schema: "cm",
                table: "TargetBehavior");
        }
    }
}
