using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddRoleCardOutcomeMetric : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RoleCardOutcomeMetric",
                schema: "dbo",
                columns: table => new
                {
                    RoleCardOutcomeMetricId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    RoleCardId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OutcomeMetricId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(3)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CreatedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoleCardOutcomeMetric", x => x.RoleCardOutcomeMetricId);
                    table.ForeignKey(
                        name: "FK_RoleCardOutcomeMetric_CreatedByPerson",
                        column: x => x.CreatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoleCardOutcomeMetric_OutcomeMetric",
                        column: x => x.OutcomeMetricId,
                        principalSchema: "cm",
                        principalTable: "OutcomeMetric",
                        principalColumn: "OutcomeMetricId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoleCardOutcomeMetric_RoleCard",
                        column: x => x.RoleCardId,
                        principalSchema: "dbo",
                        principalTable: "RoleCard",
                        principalColumn: "RoleCardId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RoleCardOutcomeMetric_CreatedByPersonId",
                schema: "dbo",
                table: "RoleCardOutcomeMetric",
                column: "CreatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_RoleCardOutcomeMetric_OutcomeMetricId",
                schema: "dbo",
                table: "RoleCardOutcomeMetric",
                column: "OutcomeMetricId");

            migrationBuilder.CreateIndex(
                name: "IX_RoleCardOutcomeMetric_RoleCard_OutcomeMetric",
                schema: "dbo",
                table: "RoleCardOutcomeMetric",
                columns: new[] { "RoleCardId", "OutcomeMetricId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RoleCardOutcomeMetric",
                schema: "dbo");
        }
    }
}
