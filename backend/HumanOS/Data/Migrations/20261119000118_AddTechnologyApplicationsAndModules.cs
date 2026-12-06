using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddTechnologyApplicationsAndModules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TechnologyApplication",
                schema: "dbo",
                columns: table => new
                {
                    TechnologyApplicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Category = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, defaultValue: "Other"),
                    Vendor = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    IsInternal = table.Column<bool>(type: "bit", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OwnerPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Criticality = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Medium"),
                    IsSystemOfRecord = table.Column<bool>(type: "bit", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false, defaultValue: "Active"),
                    IntegrationNotes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ReplacementPlanNotes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastReviewedDate = table.Column<DateOnly>(type: "date", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyApplication", x => x.TechnologyApplicationId);
                    table.ForeignKey(
                        name: "FK_TechnologyApplication_Person_CreatedByPersonId",
                        column: x => x.CreatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId");
                    table.ForeignKey(
                        name: "FK_TechnologyApplication_Person_OwnerPersonId",
                        column: x => x.OwnerPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_TechnologyApplication_Tenant_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "dbo",
                        principalTable: "Tenant",
                        principalColumn: "TenantId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TechnologyApplicationDepartment",
                schema: "dbo",
                columns: table => new
                {
                    TechnologyApplicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DepartmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyApplicationDepartment", x => new { x.TechnologyApplicationId, x.DepartmentId });
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationDepartment_Department_DepartmentId",
                        column: x => x.DepartmentId,
                        principalSchema: "dbo",
                        principalTable: "Department",
                        principalColumn: "DepartmentId");
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationDepartment_TechnologyApplication_TechnologyApplicationId",
                        column: x => x.TechnologyApplicationId,
                        principalSchema: "dbo",
                        principalTable: "TechnologyApplication",
                        principalColumn: "TechnologyApplicationId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TechnologyApplicationJobRole",
                schema: "dbo",
                columns: table => new
                {
                    TechnologyApplicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    JobRoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyApplicationJobRole", x => new { x.TechnologyApplicationId, x.JobRoleId });
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationJobRole_JobRole_JobRoleId",
                        column: x => x.JobRoleId,
                        principalSchema: "dbo",
                        principalTable: "JobRole",
                        principalColumn: "JobRoleId");
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationJobRole_TechnologyApplication_TechnologyApplicationId",
                        column: x => x.TechnologyApplicationId,
                        principalSchema: "dbo",
                        principalTable: "TechnologyApplication",
                        principalColumn: "TechnologyApplicationId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TechnologyApplicationModule",
                schema: "dbo",
                columns: table => new
                {
                    TechnologyApplicationModuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TechnologyApplicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OwnerPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Criticality = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Medium"),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false, defaultValue: "Active"),
                    AdoptionStatus = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false, defaultValue: "InUse"),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedByPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyApplicationModule", x => x.TechnologyApplicationModuleId);
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationModule_Person_CreatedByPersonId",
                        column: x => x.CreatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId");
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationModule_Person_OwnerPersonId",
                        column: x => x.OwnerPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationModule_TechnologyApplication_TechnologyApplicationId",
                        column: x => x.TechnologyApplicationId,
                        principalSchema: "dbo",
                        principalTable: "TechnologyApplication",
                        principalColumn: "TechnologyApplicationId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TechnologyApplicationProcess",
                schema: "dbo",
                columns: table => new
                {
                    TechnologyApplicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProcessDocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyApplicationProcess", x => new { x.TechnologyApplicationId, x.ProcessDocumentId });
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationProcess_ProcessDocument_ProcessDocumentId",
                        column: x => x.ProcessDocumentId,
                        principalSchema: "dbo",
                        principalTable: "ProcessDocument",
                        principalColumn: "ProcessDocumentId");
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationProcess_TechnologyApplication_TechnologyApplicationId",
                        column: x => x.TechnologyApplicationId,
                        principalSchema: "dbo",
                        principalTable: "TechnologyApplication",
                        principalColumn: "TechnologyApplicationId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TechnologyApplicationSkill",
                schema: "dbo",
                columns: table => new
                {
                    TechnologyApplicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SkillId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyApplicationSkill", x => new { x.TechnologyApplicationId, x.SkillId });
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationSkill_Skill_SkillId",
                        column: x => x.SkillId,
                        principalSchema: "dbo",
                        principalTable: "Skill",
                        principalColumn: "SkillId");
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationSkill_TechnologyApplication_TechnologyApplicationId",
                        column: x => x.TechnologyApplicationId,
                        principalSchema: "dbo",
                        principalTable: "TechnologyApplication",
                        principalColumn: "TechnologyApplicationId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TechnologyApplicationModuleDepartment",
                schema: "dbo",
                columns: table => new
                {
                    TechnologyApplicationModuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DepartmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyApplicationModuleDepartment", x => new { x.TechnologyApplicationModuleId, x.DepartmentId });
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationModuleDepartment_Department_DepartmentId",
                        column: x => x.DepartmentId,
                        principalSchema: "dbo",
                        principalTable: "Department",
                        principalColumn: "DepartmentId");
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationModuleDepartment_TechnologyApplicationModule_TechnologyApplicationModuleId",
                        column: x => x.TechnologyApplicationModuleId,
                        principalSchema: "dbo",
                        principalTable: "TechnologyApplicationModule",
                        principalColumn: "TechnologyApplicationModuleId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TechnologyApplicationModuleJobRole",
                schema: "dbo",
                columns: table => new
                {
                    TechnologyApplicationModuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    JobRoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyApplicationModuleJobRole", x => new { x.TechnologyApplicationModuleId, x.JobRoleId });
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationModuleJobRole_JobRole_JobRoleId",
                        column: x => x.JobRoleId,
                        principalSchema: "dbo",
                        principalTable: "JobRole",
                        principalColumn: "JobRoleId");
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationModuleJobRole_TechnologyApplicationModule_TechnologyApplicationModuleId",
                        column: x => x.TechnologyApplicationModuleId,
                        principalSchema: "dbo",
                        principalTable: "TechnologyApplicationModule",
                        principalColumn: "TechnologyApplicationModuleId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TechnologyApplicationModuleProcess",
                schema: "dbo",
                columns: table => new
                {
                    TechnologyApplicationModuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProcessDocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyApplicationModuleProcess", x => new { x.TechnologyApplicationModuleId, x.ProcessDocumentId });
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationModuleProcess_ProcessDocument_ProcessDocumentId",
                        column: x => x.ProcessDocumentId,
                        principalSchema: "dbo",
                        principalTable: "ProcessDocument",
                        principalColumn: "ProcessDocumentId");
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationModuleProcess_TechnologyApplicationModule_TechnologyApplicationModuleId",
                        column: x => x.TechnologyApplicationModuleId,
                        principalSchema: "dbo",
                        principalTable: "TechnologyApplicationModule",
                        principalColumn: "TechnologyApplicationModuleId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TechnologyApplicationModuleSkill",
                schema: "dbo",
                columns: table => new
                {
                    TechnologyApplicationModuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SkillId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TechnologyApplicationModuleSkill", x => new { x.TechnologyApplicationModuleId, x.SkillId });
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationModuleSkill_Skill_SkillId",
                        column: x => x.SkillId,
                        principalSchema: "dbo",
                        principalTable: "Skill",
                        principalColumn: "SkillId");
                    table.ForeignKey(
                        name: "FK_TechnologyApplicationModuleSkill_TechnologyApplicationModule_TechnologyApplicationModuleId",
                        column: x => x.TechnologyApplicationModuleId,
                        principalSchema: "dbo",
                        principalTable: "TechnologyApplicationModule",
                        principalColumn: "TechnologyApplicationModuleId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyApplication_CreatedByPersonId",
                schema: "dbo",
                table: "TechnologyApplication",
                column: "CreatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyApplication_OwnerPersonId",
                schema: "dbo",
                table: "TechnologyApplication",
                column: "OwnerPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyApplication_TenantId",
                schema: "dbo",
                table: "TechnologyApplication",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyApplicationDepartment_DepartmentId",
                schema: "dbo",
                table: "TechnologyApplicationDepartment",
                column: "DepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyApplicationJobRole_JobRoleId",
                schema: "dbo",
                table: "TechnologyApplicationJobRole",
                column: "JobRoleId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyApplicationModule_CreatedByPersonId",
                schema: "dbo",
                table: "TechnologyApplicationModule",
                column: "CreatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyApplicationModule_OwnerPersonId",
                schema: "dbo",
                table: "TechnologyApplicationModule",
                column: "OwnerPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyApplicationModule_TechnologyApplicationId",
                schema: "dbo",
                table: "TechnologyApplicationModule",
                column: "TechnologyApplicationId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyApplicationModuleDepartment_DepartmentId",
                schema: "dbo",
                table: "TechnologyApplicationModuleDepartment",
                column: "DepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyApplicationModuleJobRole_JobRoleId",
                schema: "dbo",
                table: "TechnologyApplicationModuleJobRole",
                column: "JobRoleId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyApplicationModuleProcess_ProcessDocumentId",
                schema: "dbo",
                table: "TechnologyApplicationModuleProcess",
                column: "ProcessDocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyApplicationModuleSkill_SkillId",
                schema: "dbo",
                table: "TechnologyApplicationModuleSkill",
                column: "SkillId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyApplicationProcess_ProcessDocumentId",
                schema: "dbo",
                table: "TechnologyApplicationProcess",
                column: "ProcessDocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_TechnologyApplicationSkill_SkillId",
                schema: "dbo",
                table: "TechnologyApplicationSkill",
                column: "SkillId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TechnologyApplicationDepartment",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "TechnologyApplicationJobRole",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "TechnologyApplicationModuleDepartment",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "TechnologyApplicationModuleJobRole",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "TechnologyApplicationModuleProcess",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "TechnologyApplicationModuleSkill",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "TechnologyApplicationProcess",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "TechnologyApplicationSkill",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "TechnologyApplicationModule",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "TechnologyApplication",
                schema: "dbo");
        }
    }
}
