using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddMetricEvidencePlan : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MetricEvidencePlan",
                schema: "cm",
                columns: table => new
                {
                    MetricEvidencePlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NarrativeVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OutcomeMetricId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CollectionMethodCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CollectionMethodNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ExpectedEvidence = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ReadinessStatusCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false, defaultValue: "needs_setup"),
                    ReadinessNotes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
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
                    table.PrimaryKey("PK_MetricEvidencePlan", x => x.MetricEvidencePlanId);
                    table.CheckConstraint("CK_MetricEvidencePlan_CollectionMethodCode_NotEmpty", "LEN(TRIM([CollectionMethodCode])) > 0");
                    table.CheckConstraint("CK_MetricEvidencePlan_DeletedState", "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
                    table.CheckConstraint("CK_MetricEvidencePlan_ReadinessStatusCode_NotEmpty", "LEN(TRIM([ReadinessStatusCode])) > 0");
                    table.ForeignKey(
                        name: "FK_MetricEvidencePlan_CreatedByPerson",
                        column: x => x.CreatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MetricEvidencePlan_DeletedByPerson",
                        column: x => x.DeletedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MetricEvidencePlan_NarrativeVersion",
                        column: x => x.NarrativeVersionId,
                        principalSchema: "cm",
                        principalTable: "ChangeNarrativeVersion",
                        principalColumn: "ChangeNarrativeVersionId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MetricEvidencePlan_OutcomeMetric",
                        column: x => x.OutcomeMetricId,
                        principalSchema: "cm",
                        principalTable: "OutcomeMetric",
                        principalColumn: "OutcomeMetricId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MetricEvidencePlan_UpdatedByPerson",
                        column: x => x.UpdatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MetricEvidencePlan_CreatedByPersonId",
                schema: "cm",
                table: "MetricEvidencePlan",
                column: "CreatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_MetricEvidencePlan_DeletedByPersonId",
                schema: "cm",
                table: "MetricEvidencePlan",
                column: "DeletedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_MetricEvidencePlan_NarrativeVersionId",
                schema: "cm",
                table: "MetricEvidencePlan",
                column: "NarrativeVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_MetricEvidencePlan_TenantId",
                schema: "cm",
                table: "MetricEvidencePlan",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_MetricEvidencePlan_UpdatedByPersonId",
                schema: "cm",
                table: "MetricEvidencePlan",
                column: "UpdatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "UX_MetricEvidencePlan_OutcomeMetricId",
                schema: "cm",
                table: "MetricEvidencePlan",
                column: "OutcomeMetricId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MetricEvidencePlan",
                schema: "cm");
        }
    }
}
