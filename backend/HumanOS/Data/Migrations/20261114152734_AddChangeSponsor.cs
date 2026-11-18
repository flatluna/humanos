using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddChangeSponsor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SponsorEngagementStatusType",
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
                    table.PrimaryKey("PK_SponsorEngagementStatusType", x => x.TypeId);
                    table.CheckConstraint("CK_SponsorEngagementStatusType_Code_NotEmpty", "LEN(TRIM([Code])) > 0");
                    table.CheckConstraint("CK_SponsorEngagementStatusType_SortOrder_Positive", "[SortOrder] > 0");
                });

            migrationBuilder.CreateTable(
                name: "SponsorshipRoleType",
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
                    table.PrimaryKey("PK_SponsorshipRoleType", x => x.TypeId);
                    table.CheckConstraint("CK_SponsorshipRoleType_Code_NotEmpty", "LEN(TRIM([Code])) > 0");
                    table.CheckConstraint("CK_SponsorshipRoleType_SortOrder_Positive", "[SortOrder] > 0");
                });

            migrationBuilder.CreateTable(
                name: "ChangeSponsor",
                schema: "cm",
                columns: table => new
                {
                    ChangeSponsorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InitiativeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SponsorshipRoleTypeId = table.Column<short>(type: "smallint", nullable: false),
                    EngagementStatusTypeId = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)3),
                    VisibilityScore = table.Column<byte>(type: "tinyint", nullable: true),
                    SponsorshipScore = table.Column<byte>(type: "tinyint", nullable: true),
                    LastAssessedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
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
                    table.PrimaryKey("PK_ChangeSponsor", x => x.ChangeSponsorId);
                    table.CheckConstraint("CK_ChangeSponsor_DeletedState", "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
                    table.CheckConstraint("CK_ChangeSponsor_SponsorshipScore_Range", "[SponsorshipScore] IS NULL OR [SponsorshipScore] BETWEEN 1 AND 5");
                    table.CheckConstraint("CK_ChangeSponsor_VisibilityScore_Range", "[VisibilityScore] IS NULL OR [VisibilityScore] BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_ChangeSponsor_CreatedByPerson",
                        column: x => x.CreatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeSponsor_DeletedByPerson",
                        column: x => x.DeletedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeSponsor_EngagementStatusType",
                        column: x => x.EngagementStatusTypeId,
                        principalSchema: "ref",
                        principalTable: "SponsorEngagementStatusType",
                        principalColumn: "TypeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeSponsor_Initiative",
                        column: x => x.InitiativeId,
                        principalSchema: "cm",
                        principalTable: "TransformationInitiative",
                        principalColumn: "InitiativeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeSponsor_Person",
                        column: x => x.PersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeSponsor_SponsorshipRoleType",
                        column: x => x.SponsorshipRoleTypeId,
                        principalSchema: "ref",
                        principalTable: "SponsorshipRoleType",
                        principalColumn: "TypeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeSponsor_UpdatedByPerson",
                        column: x => x.UpdatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "ref",
                table: "SponsorEngagementStatusType",
                columns: new[] { "TypeId", "Code", "CreatedAtUtc", "Description", "IsActive", "IsSystem", "Name", "SortOrder" },
                values: new object[,]
                {
                    { (short)1, "ACTIVE", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Visibly and consistently supporting the change.", true, true, "Active", (short)1 },
                    { (short)2, "PASSIVE", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Nominally supportive but not visibly engaged.", true, true, "Passive", (short)2 },
                    { (short)3, "NOT_ENGAGED", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Has not yet taken part in sponsorship activities.", true, true, "Not Engaged", (short)3 },
                    { (short)4, "RESISTANT", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "Actively or passively working against the change.", true, true, "Resistant", (short)4 }
                });

            migrationBuilder.InsertData(
                schema: "ref",
                table: "SponsorshipRoleType",
                columns: new[] { "TypeId", "Code", "CreatedAtUtc", "Description", "IsActive", "IsSystem", "Name", "SortOrder" },
                values: new object[,]
                {
                    { (short)1, "PRIMARY_SPONSOR", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "The single accountable executive sponsor.", true, true, "Primary Sponsor", (short)1 },
                    { (short)2, "COALITION_MEMBER", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "A supporting member of the guiding coalition.", true, true, "Coalition Member", (short)2 },
                    { (short)3, "INFLUENCER", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "An informal leader whose visible support helps adoption.", true, true, "Influencer", (short)3 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_ChangeSponsor_CreatedByPersonId",
                schema: "cm",
                table: "ChangeSponsor",
                column: "CreatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeSponsor_DeletedByPersonId",
                schema: "cm",
                table: "ChangeSponsor",
                column: "DeletedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeSponsor_EngagementStatusTypeId",
                schema: "cm",
                table: "ChangeSponsor",
                column: "EngagementStatusTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeSponsor_InitiativeId",
                schema: "cm",
                table: "ChangeSponsor",
                column: "InitiativeId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeSponsor_PersonId",
                schema: "cm",
                table: "ChangeSponsor",
                column: "PersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeSponsor_SponsorshipRoleTypeId",
                schema: "cm",
                table: "ChangeSponsor",
                column: "SponsorshipRoleTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeSponsor_TenantId",
                schema: "cm",
                table: "ChangeSponsor",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeSponsor_UpdatedByPersonId",
                schema: "cm",
                table: "ChangeSponsor",
                column: "UpdatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "UX_ChangeSponsor_Initiative_Person",
                schema: "cm",
                table: "ChangeSponsor",
                columns: new[] { "InitiativeId", "PersonId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_SponsorEngagementStatusType_Code",
                schema: "ref",
                table: "SponsorEngagementStatusType",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_SponsorshipRoleType_Code",
                schema: "ref",
                table: "SponsorshipRoleType",
                column: "Code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ChangeSponsor",
                schema: "cm");

            migrationBuilder.DropTable(
                name: "SponsorEngagementStatusType",
                schema: "ref");

            migrationBuilder.DropTable(
                name: "SponsorshipRoleType",
                schema: "ref");
        }
    }
}
