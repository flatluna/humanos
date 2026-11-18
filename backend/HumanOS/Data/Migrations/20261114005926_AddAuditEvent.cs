using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAuditEvent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "audit");

            migrationBuilder.CreateTable(
                name: "AuditEvent",
                schema: "audit",
                columns: table => new
                {
                    AuditEventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CorrelationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ActorTenantUserPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ActorOID = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EntityType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    EntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OperationCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    BeforeValuesJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AfterValuesJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ChangeReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    PayloadHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditEvent", x => x.AuditEventId);
                    table.CheckConstraint("CK_AuditEvent_ActorType_Allowed", "[ActorType] IN ('USER', 'SYSTEM', 'AGENT', 'INTEGRATION')");
                    table.CheckConstraint("CK_AuditEvent_AfterValuesJson_Valid", "[AfterValuesJson] IS NULL OR ISJSON([AfterValuesJson]) = 1");
                    table.CheckConstraint("CK_AuditEvent_BeforeValuesJson_Valid", "[BeforeValuesJson] IS NULL OR ISJSON([BeforeValuesJson]) = 1");
                    table.CheckConstraint("CK_AuditEvent_EntityType_NotEmpty", "LEN(TRIM([EntityType])) > 0");
                    table.CheckConstraint("CK_AuditEvent_OperationCode_Allowed", "[OperationCode] IN ('CREATE', 'UPDATE', 'SUBMIT', 'APPROVE', 'REJECT', 'SUPERSEDE', 'DELETE')");
                    table.ForeignKey(
                        name: "FK_AuditEvent_ActorTenantUserPerson",
                        column: x => x.ActorTenantUserPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AuditEvent_ActorTenantUserPersonId",
                schema: "audit",
                table: "AuditEvent",
                column: "ActorTenantUserPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_AuditEvent_CorrelationId",
                schema: "audit",
                table: "AuditEvent",
                column: "CorrelationId");

            migrationBuilder.CreateIndex(
                name: "IX_AuditEvent_EntityType_EntityId",
                schema: "audit",
                table: "AuditEvent",
                columns: new[] { "EntityType", "EntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditEvent_OccurredAtUtc",
                schema: "audit",
                table: "AuditEvent",
                column: "OccurredAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_AuditEvent_TenantId",
                schema: "audit",
                table: "AuditEvent",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AuditEvent",
                schema: "audit");
        }
    }
}
