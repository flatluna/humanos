using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAdoptionPlan : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AdoptionPlan",
                schema: "cm",
                columns: table => new
                {
                    AdoptionPlanId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NarrativeVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TargetBehaviorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdoptionMetricId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SupportTypeCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    SupportSummary = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ResponseOwnerPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ResponseOwnerRoleCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    ReadinessStatusCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "incomplete"),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    PlannedCapabilitySignal = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    PlannedMotivationSignal = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    PlannedBarrierSource = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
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
                    table.PrimaryKey("PK_AdoptionPlan", x => x.AdoptionPlanId);
                    table.CheckConstraint("CK_AdoptionPlan_DeletedState", "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
                    table.CheckConstraint("CK_AdoptionPlan_ReadinessStatusCode_NotEmpty", "LEN(TRIM([ReadinessStatusCode])) > 0");
                    table.CheckConstraint("CK_AdoptionPlan_SupportTypeCode_NotEmpty", "LEN(TRIM([SupportTypeCode])) > 0");
                    table.ForeignKey(
                        name: "FK_AdoptionPlan_AdoptionMetric",
                        column: x => x.AdoptionMetricId,
                        principalSchema: "cm",
                        principalTable: "OutcomeMetric",
                        principalColumn: "OutcomeMetricId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdoptionPlan_CreatedByPerson",
                        column: x => x.CreatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdoptionPlan_DeletedByPerson",
                        column: x => x.DeletedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdoptionPlan_NarrativeVersion",
                        column: x => x.NarrativeVersionId,
                        principalSchema: "cm",
                        principalTable: "ChangeNarrativeVersion",
                        principalColumn: "ChangeNarrativeVersionId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdoptionPlan_ResponseOwnerPerson",
                        column: x => x.ResponseOwnerPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdoptionPlan_TargetBehavior",
                        column: x => x.TargetBehaviorId,
                        principalSchema: "cm",
                        principalTable: "TargetBehavior",
                        principalColumn: "TargetBehaviorId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdoptionPlan_UpdatedByPerson",
                        column: x => x.UpdatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AdoptionPlan_AdoptionMetricId",
                schema: "cm",
                table: "AdoptionPlan",
                column: "AdoptionMetricId");

            migrationBuilder.CreateIndex(
                name: "IX_AdoptionPlan_CreatedByPersonId",
                schema: "cm",
                table: "AdoptionPlan",
                column: "CreatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_AdoptionPlan_DeletedByPersonId",
                schema: "cm",
                table: "AdoptionPlan",
                column: "DeletedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_AdoptionPlan_NarrativeVersionId",
                schema: "cm",
                table: "AdoptionPlan",
                column: "NarrativeVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_AdoptionPlan_ResponseOwnerPersonId",
                schema: "cm",
                table: "AdoptionPlan",
                column: "ResponseOwnerPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_AdoptionPlan_TenantId",
                schema: "cm",
                table: "AdoptionPlan",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_AdoptionPlan_UpdatedByPersonId",
                schema: "cm",
                table: "AdoptionPlan",
                column: "UpdatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "UX_AdoptionPlan_TargetBehaviorId",
                schema: "cm",
                table: "AdoptionPlan",
                column: "TargetBehaviorId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AdoptionPlan",
                schema: "cm");
        }
    }
}
