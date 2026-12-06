using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddRoleCommunications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Version",
                schema: "dbo",
                table: "RoleCard",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateTable(
                name: "RoleCommunicationAssignment",
                schema: "cm",
                columns: table => new
                {
                    CommunicationAssignmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InitiativeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoleCardId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoleCardVersion = table.Column<int>(type: "int", nullable: false),
                    ManagerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    DeliveryChannel = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    SnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    PreparedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    PreparedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SentAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    SentByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OpenedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    AcknowledgedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    AcknowledgedRoleCardVersion = table.Column<int>(type: "int", nullable: true),
                    CommunicationVersion = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    SupersededAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    CancelledAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    CancelledByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CancellationReason = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoleCommunicationAssignment", x => x.CommunicationAssignmentId);
                    table.ForeignKey(
                        name: "FK_RoleCommunicationAssignment_JobRole_RoleId",
                        column: x => x.RoleId,
                        principalSchema: "dbo",
                        principalTable: "JobRole",
                        principalColumn: "JobRoleId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoleCommunicationAssignment_Person_CancelledByPersonId",
                        column: x => x.CancelledByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoleCommunicationAssignment_Person_ManagerId",
                        column: x => x.ManagerId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoleCommunicationAssignment_Person_PersonId",
                        column: x => x.PersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoleCommunicationAssignment_Person_PreparedByPersonId",
                        column: x => x.PreparedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoleCommunicationAssignment_Person_SentByPersonId",
                        column: x => x.SentByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoleCommunicationAssignment_RoleCard_RoleCardId",
                        column: x => x.RoleCardId,
                        principalSchema: "dbo",
                        principalTable: "RoleCard",
                        principalColumn: "RoleCardId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoleCommunicationAssignment_TransformationInitiative_InitiativeId",
                        column: x => x.InitiativeId,
                        principalSchema: "cm",
                        principalTable: "TransformationInitiative",
                        principalColumn: "InitiativeId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CommunicationClarificationRequest",
                schema: "cm",
                columns: table => new
                {
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    CommunicationAssignmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ManagerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OptionalQuestion = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    CompletedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommunicationClarificationRequest", x => x.RequestId);
                    table.ForeignKey(
                        name: "FK_CommunicationClarificationRequest_Person_CompletedByPersonId",
                        column: x => x.CompletedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CommunicationClarificationRequest_Person_ManagerId",
                        column: x => x.ManagerId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CommunicationClarificationRequest_Person_PersonId",
                        column: x => x.PersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CommunicationClarificationRequest_RoleCommunicationAssignment_CommunicationAssignmentId",
                        column: x => x.CommunicationAssignmentId,
                        principalSchema: "cm",
                        principalTable: "RoleCommunicationAssignment",
                        principalColumn: "CommunicationAssignmentId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RoleCommunicationEvent",
                schema: "cm",
                columns: table => new
                {
                    EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    CommunicationAssignmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EventType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    EventAtUtc = table.Column<DateTime>(type: "datetime2(7)", nullable: false),
                    ActorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Metadata = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoleCommunicationEvent", x => x.EventId);
                    table.ForeignKey(
                        name: "FK_RoleCommunicationEvent_Person_ActorId",
                        column: x => x.ActorId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RoleCommunicationEvent_RoleCommunicationAssignment_CommunicationAssignmentId",
                        column: x => x.CommunicationAssignmentId,
                        principalSchema: "cm",
                        principalTable: "RoleCommunicationAssignment",
                        principalColumn: "CommunicationAssignmentId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CommunicationClarificationRequest_CommunicationAssignmentId",
                schema: "cm",
                table: "CommunicationClarificationRequest",
                column: "CommunicationAssignmentId");

            migrationBuilder.CreateIndex(
                name: "IX_CommunicationClarificationRequest_CompletedByPersonId",
                schema: "cm",
                table: "CommunicationClarificationRequest",
                column: "CompletedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_CommunicationClarificationRequest_ManagerId_Status",
                schema: "cm",
                table: "CommunicationClarificationRequest",
                columns: new[] { "ManagerId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CommunicationClarificationRequest_PersonId",
                schema: "cm",
                table: "CommunicationClarificationRequest",
                column: "PersonId");

            migrationBuilder.CreateIndex(
                name: "IX_RoleCommunicationAssignment_CancelledByPersonId",
                schema: "cm",
                table: "RoleCommunicationAssignment",
                column: "CancelledByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_RoleCommunicationAssignment_Initiative_Status",
                schema: "cm",
                table: "RoleCommunicationAssignment",
                columns: new[] { "InitiativeId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_RoleCommunicationAssignment_Manager",
                schema: "cm",
                table: "RoleCommunicationAssignment",
                column: "ManagerId");

            migrationBuilder.CreateIndex(
                name: "IX_RoleCommunicationAssignment_Person_Status",
                schema: "cm",
                table: "RoleCommunicationAssignment",
                columns: new[] { "PersonId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_RoleCommunicationAssignment_PreparedByPersonId",
                schema: "cm",
                table: "RoleCommunicationAssignment",
                column: "PreparedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_RoleCommunicationAssignment_RoleCardId",
                schema: "cm",
                table: "RoleCommunicationAssignment",
                column: "RoleCardId");

            migrationBuilder.CreateIndex(
                name: "IX_RoleCommunicationAssignment_RoleId",
                schema: "cm",
                table: "RoleCommunicationAssignment",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_RoleCommunicationAssignment_SentByPersonId",
                schema: "cm",
                table: "RoleCommunicationAssignment",
                column: "SentByPersonId");

            migrationBuilder.CreateIndex(
                name: "UX_RoleCommunicationAssignment_ActiveVersion",
                schema: "cm",
                table: "RoleCommunicationAssignment",
                columns: new[] { "InitiativeId", "PersonId", "RoleId", "RoleCardId", "RoleCardVersion" },
                unique: true,
                filter: "[Status] <> 'Superseded' AND [Status] <> 'Cancelled'");

            migrationBuilder.CreateIndex(
                name: "IX_RoleCommunicationEvent_ActorId",
                schema: "cm",
                table: "RoleCommunicationEvent",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_RoleCommunicationEvent_CommunicationAssignmentId_EventAtUtc",
                schema: "cm",
                table: "RoleCommunicationEvent",
                columns: new[] { "CommunicationAssignmentId", "EventAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CommunicationClarificationRequest",
                schema: "cm");

            migrationBuilder.DropTable(
                name: "RoleCommunicationEvent",
                schema: "cm");

            migrationBuilder.DropTable(
                name: "RoleCommunicationAssignment",
                schema: "cm");

            migrationBuilder.DropColumn(
                name: "Version",
                schema: "dbo",
                table: "RoleCard");
        }
    }
}
