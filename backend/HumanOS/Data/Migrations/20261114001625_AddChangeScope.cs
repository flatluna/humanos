using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddChangeScope : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "InclusionType",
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
                    table.PrimaryKey("PK_InclusionType", x => x.TypeId);
                    table.CheckConstraint("CK_InclusionType_Code_NotEmpty", "LEN(TRIM([Code])) > 0");
                    table.CheckConstraint("CK_InclusionType_SortOrder_Positive", "[SortOrder] > 0");
                });

            migrationBuilder.CreateTable(
                name: "ScopeChangeType",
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
                    table.PrimaryKey("PK_ScopeChangeType", x => x.TypeId);
                    table.CheckConstraint("CK_ScopeChangeType_Code_NotEmpty", "LEN(TRIM([Code])) > 0");
                    table.CheckConstraint("CK_ScopeChangeType_SortOrder_Positive", "[SortOrder] > 0");
                });

            migrationBuilder.CreateTable(
                name: "ScopeType",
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
                    table.PrimaryKey("PK_ScopeType", x => x.TypeId);
                    table.CheckConstraint("CK_ScopeType_Code_NotEmpty", "LEN(TRIM([Code])) > 0");
                    table.CheckConstraint("CK_ScopeType_SortOrder_Positive", "[SortOrder] > 0");
                });

            migrationBuilder.CreateTable(
                name: "ChangeScope",
                schema: "cm",
                columns: table => new
                {
                    ChangeScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NarrativeVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScopeTypeId = table.Column<short>(type: "smallint", nullable: false),
                    ReferenceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InclusionTypeId = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)3),
                    ChangeTypeId = table.Column<short>(type: "smallint", nullable: true),
                    ScopeStatement = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    InformationConfidenceTypeId = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)1),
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
                    table.PrimaryKey("PK_ChangeScope", x => x.ChangeScopeId);
                    table.CheckConstraint("CK_ChangeScope_DeletedState", "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
                    table.CheckConstraint("CK_ChangeScope_ScopeStatement_NotEmpty", "LEN(TRIM([ScopeStatement])) > 0");
                    table.ForeignKey(
                        name: "FK_ChangeScope_CreatedByPerson",
                        column: x => x.CreatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeScope_DeletedByPerson",
                        column: x => x.DeletedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeScope_InclusionType",
                        column: x => x.InclusionTypeId,
                        principalSchema: "ref",
                        principalTable: "InclusionType",
                        principalColumn: "TypeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeScope_InformationConfidenceType",
                        column: x => x.InformationConfidenceTypeId,
                        principalSchema: "ref",
                        principalTable: "InformationConfidenceType",
                        principalColumn: "TypeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeScope_NarrativeVersion",
                        column: x => x.NarrativeVersionId,
                        principalSchema: "cm",
                        principalTable: "ChangeNarrativeVersion",
                        principalColumn: "ChangeNarrativeVersionId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeScope_ScopeChangeType",
                        column: x => x.ChangeTypeId,
                        principalSchema: "ref",
                        principalTable: "ScopeChangeType",
                        principalColumn: "TypeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeScope_ScopeType",
                        column: x => x.ScopeTypeId,
                        principalSchema: "ref",
                        principalTable: "ScopeType",
                        principalColumn: "TypeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeScope_UpdatedByPerson",
                        column: x => x.UpdatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "ref",
                table: "InclusionType",
                columns: new[] { "TypeId", "Code", "CreatedAtUtc", "Description", "IsActive", "IsSystem", "Name", "SortOrder" },
                values: new object[,]
                {
                    { (short)1, "IN_SCOPE", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Explicitly included.", true, true, "In Scope", (short)1 },
                    { (short)2, "OUT_OF_SCOPE", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Explicitly excluded.", true, true, "Out of Scope", (short)2 },
                    { (short)3, "TO_BE_CONFIRMED", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Not yet resolved.", true, true, "To Be Confirmed", (short)3 }
                });

            migrationBuilder.InsertData(
                schema: "ref",
                table: "ScopeChangeType",
                columns: new[] { "TypeId", "Code", "CreatedAtUtc", "Description", "IsActive", "IsSystem", "Name", "SortOrder" },
                values: new object[,]
                {
                    { (short)1, "INTRODUCE", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "A new element is being introduced.", true, true, "Introduce", (short)1 },
                    { (short)2, "MODIFY", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "An existing element is being modified.", true, true, "Modify", (short)2 },
                    { (short)3, "REPLACE", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "An existing element is being replaced.", true, true, "Replace", (short)3 },
                    { (short)4, "INTEGRATE", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "An element is being integrated with another.", true, true, "Integrate", (short)4 },
                    { (short)5, "RETIRE", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "An existing element is being retired.", true, true, "Retire", (short)5 },
                    { (short)6, "NOT_DETERMINED", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "The type of change is not yet known.", true, true, "Not Determined", (short)6 }
                });

            migrationBuilder.InsertData(
                schema: "ref",
                table: "ScopeType",
                columns: new[] { "TypeId", "Code", "CreatedAtUtc", "Description", "IsActive", "IsSystem", "Name", "SortOrder" },
                values: new object[,]
                {
                    { (short)1, "PROCESS", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "A business process affected by the change.", true, true, "Process", (short)1 },
                    { (short)2, "POLICY", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "A governing policy affected by the change.", true, true, "Policy", (short)2 },
                    { (short)3, "TECHNOLOGY", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "An application or system affected by the change.", true, true, "Technology", (short)3 },
                    { (short)4, "ORGANIZATION", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "A whole organization affected by the change.", true, true, "Organization", (short)4 },
                    { (short)5, "DEPARTMENT", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "A department/unit affected by the change.", true, true, "Department", (short)5 },
                    { (short)6, "ROLE", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "A job role affected by the change.", true, true, "Role", (short)6 },
                    { (short)7, "LOCATION", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "A physical or virtual location affected by the change.", true, true, "Location", (short)7 },
                    { (short)8, "POPULATION", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "A population/group of people affected by the change.", true, true, "Population", (short)8 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_ChangeScope_ChangeTypeId",
                schema: "cm",
                table: "ChangeScope",
                column: "ChangeTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeScope_CreatedByPersonId",
                schema: "cm",
                table: "ChangeScope",
                column: "CreatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeScope_DeletedByPersonId",
                schema: "cm",
                table: "ChangeScope",
                column: "DeletedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeScope_InclusionTypeId",
                schema: "cm",
                table: "ChangeScope",
                column: "InclusionTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeScope_InformationConfidenceTypeId",
                schema: "cm",
                table: "ChangeScope",
                column: "InformationConfidenceTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeScope_NarrativeVersionId",
                schema: "cm",
                table: "ChangeScope",
                column: "NarrativeVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeScope_ReferenceId",
                schema: "cm",
                table: "ChangeScope",
                column: "ReferenceId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeScope_ScopeTypeId",
                schema: "cm",
                table: "ChangeScope",
                column: "ScopeTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeScope_ScopeTypeId_ReferenceId",
                schema: "cm",
                table: "ChangeScope",
                columns: new[] { "ScopeTypeId", "ReferenceId" });

            migrationBuilder.CreateIndex(
                name: "IX_ChangeScope_TenantId",
                schema: "cm",
                table: "ChangeScope",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeScope_UpdatedByPersonId",
                schema: "cm",
                table: "ChangeScope",
                column: "UpdatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "UX_InclusionType_Code",
                schema: "ref",
                table: "InclusionType",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_ScopeChangeType_Code",
                schema: "ref",
                table: "ScopeChangeType",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_ScopeType_Code",
                schema: "ref",
                table: "ScopeType",
                column: "Code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ChangeScope",
                schema: "cm");

            migrationBuilder.DropTable(
                name: "InclusionType",
                schema: "ref");

            migrationBuilder.DropTable(
                name: "ScopeChangeType",
                schema: "ref");

            migrationBuilder.DropTable(
                name: "ScopeType",
                schema: "ref");
        }
    }
}
