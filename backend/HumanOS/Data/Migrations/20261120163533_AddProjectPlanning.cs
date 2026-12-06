using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProjectPlanning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DeliveryApproachCode",
                schema: "cm",
                table: "TransformationInitiative",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ProjectOwnerPersonId",
                schema: "cm",
                table: "TransformationInitiative",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ProjectMilestone",
                schema: "cm",
                columns: table => new
                {
                    ProjectMilestoneId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InitiativeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SequenceOrder = table.Column<int>(type: "int", nullable: false),
                    TargetDate = table.Column<DateOnly>(type: "date", nullable: true),
                    OwnerPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsGoLive = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    WhatWillBeDelivered = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    WhoWillBeImpacted = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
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
                    table.PrimaryKey("PK_ProjectMilestone", x => x.ProjectMilestoneId);
                    table.CheckConstraint("CK_ProjectMilestone_DeletedState", "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_ProjectMilestone_CreatedByPerson",
                        column: x => x.CreatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectMilestone_DeletedByPerson",
                        column: x => x.DeletedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectMilestone_Initiative",
                        column: x => x.InitiativeId,
                        principalSchema: "cm",
                        principalTable: "TransformationInitiative",
                        principalColumn: "InitiativeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectMilestone_OwnerPerson",
                        column: x => x.OwnerPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectMilestone_UpdatedByPerson",
                        column: x => x.UpdatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProjectActionItem",
                schema: "cm",
                columns: table => new
                {
                    ProjectActionItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MilestoneId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceTypeCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    RelatedTargetBehaviorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RelatedChangeImpactId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ActionStatement = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    OwnerPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OwnerRoleCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ExpectedResult = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    StatusCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Draft"),
                    IsLateWarning = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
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
                    table.PrimaryKey("PK_ProjectActionItem", x => x.ProjectActionItemId);
                    table.CheckConstraint("CK_ProjectActionItem_DeletedState", "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
                    table.CheckConstraint("CK_ProjectActionItem_SourceTypeCode", "[SourceTypeCode] IN ('BehaviorReadiness', 'ImpactRemediation')");
                    table.CheckConstraint("CK_ProjectActionItem_SourceTypeExclusive", "([SourceTypeCode] = 'BehaviorReadiness' AND [RelatedTargetBehaviorId] IS NOT NULL AND [RelatedChangeImpactId] IS NULL) OR ([SourceTypeCode] = 'ImpactRemediation' AND [RelatedChangeImpactId] IS NOT NULL AND [RelatedTargetBehaviorId] IS NULL)");
                    table.CheckConstraint("CK_ProjectActionItem_StatusCode", "[StatusCode] IN ('Draft', 'Open', 'InProgress', 'Completed')");
                    table.ForeignKey(
                        name: "FK_ProjectActionItem_CreatedByPerson",
                        column: x => x.CreatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectActionItem_DeletedByPerson",
                        column: x => x.DeletedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectActionItem_Milestone",
                        column: x => x.MilestoneId,
                        principalSchema: "cm",
                        principalTable: "ProjectMilestone",
                        principalColumn: "ProjectMilestoneId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectActionItem_OwnerPerson",
                        column: x => x.OwnerPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectActionItem_RelatedChangeImpact",
                        column: x => x.RelatedChangeImpactId,
                        principalSchema: "cm",
                        principalTable: "ChangeImpact",
                        principalColumn: "ChangeImpactId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectActionItem_RelatedTargetBehavior",
                        column: x => x.RelatedTargetBehaviorId,
                        principalSchema: "cm",
                        principalTable: "TargetBehavior",
                        principalColumn: "TargetBehaviorId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectActionItem_UpdatedByPerson",
                        column: x => x.UpdatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TransformationInitiative_ProjectOwnerPersonId",
                schema: "cm",
                table: "TransformationInitiative",
                column: "ProjectOwnerPersonId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TransformationInitiative_DeliveryApproachCode",
                schema: "cm",
                table: "TransformationInitiative",
                sql: "[DeliveryApproachCode] IS NULL OR [DeliveryApproachCode] IN ('Sequential', 'Iterative', 'Hybrid')");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectActionItem_CreatedByPersonId",
                schema: "cm",
                table: "ProjectActionItem",
                column: "CreatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectActionItem_DeletedByPersonId",
                schema: "cm",
                table: "ProjectActionItem",
                column: "DeletedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectActionItem_MilestoneId",
                schema: "cm",
                table: "ProjectActionItem",
                column: "MilestoneId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectActionItem_OwnerPersonId",
                schema: "cm",
                table: "ProjectActionItem",
                column: "OwnerPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectActionItem_RelatedChangeImpactId",
                schema: "cm",
                table: "ProjectActionItem",
                column: "RelatedChangeImpactId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectActionItem_RelatedTargetBehaviorId",
                schema: "cm",
                table: "ProjectActionItem",
                column: "RelatedTargetBehaviorId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectActionItem_TenantId",
                schema: "cm",
                table: "ProjectActionItem",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectActionItem_UpdatedByPersonId",
                schema: "cm",
                table: "ProjectActionItem",
                column: "UpdatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectMilestone_CreatedByPersonId",
                schema: "cm",
                table: "ProjectMilestone",
                column: "CreatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectMilestone_DeletedByPersonId",
                schema: "cm",
                table: "ProjectMilestone",
                column: "DeletedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectMilestone_Initiative_SequenceOrder",
                schema: "cm",
                table: "ProjectMilestone",
                columns: new[] { "InitiativeId", "SequenceOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_ProjectMilestone_OwnerPersonId",
                schema: "cm",
                table: "ProjectMilestone",
                column: "OwnerPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectMilestone_TenantId",
                schema: "cm",
                table: "ProjectMilestone",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectMilestone_UpdatedByPersonId",
                schema: "cm",
                table: "ProjectMilestone",
                column: "UpdatedByPersonId");

            migrationBuilder.AddForeignKey(
                name: "FK_TransformationInitiative_ProjectOwnerPerson",
                schema: "cm",
                table: "TransformationInitiative",
                column: "ProjectOwnerPersonId",
                principalSchema: "dbo",
                principalTable: "Person",
                principalColumn: "PersonId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TransformationInitiative_ProjectOwnerPerson",
                schema: "cm",
                table: "TransformationInitiative");

            migrationBuilder.DropTable(
                name: "ProjectActionItem",
                schema: "cm");

            migrationBuilder.DropTable(
                name: "ProjectMilestone",
                schema: "cm");

            migrationBuilder.DropIndex(
                name: "IX_TransformationInitiative_ProjectOwnerPersonId",
                schema: "cm",
                table: "TransformationInitiative");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TransformationInitiative_DeliveryApproachCode",
                schema: "cm",
                table: "TransformationInitiative");

            migrationBuilder.DropColumn(
                name: "DeliveryApproachCode",
                schema: "cm",
                table: "TransformationInitiative");

            migrationBuilder.DropColumn(
                name: "ProjectOwnerPersonId",
                schema: "cm",
                table: "TransformationInitiative");
        }
    }
}
