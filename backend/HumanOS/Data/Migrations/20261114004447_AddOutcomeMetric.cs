using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddOutcomeMetric : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BaselineStatusType",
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
                    table.PrimaryKey("PK_BaselineStatusType", x => x.TypeId);
                    table.CheckConstraint("CK_BaselineStatusType_Code_NotEmpty", "LEN(TRIM([Code])) > 0");
                    table.CheckConstraint("CK_BaselineStatusType_SortOrder_Positive", "[SortOrder] > 0");
                });

            migrationBuilder.CreateTable(
                name: "OutcomeMetric",
                schema: "cm",
                columns: table => new
                {
                    OutcomeMetricId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NarrativeVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OutcomeCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    OutcomeName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    OutcomeStatement = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    MetricName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Formula = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    UnitOfMeasure = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    DirectionCode = table.Column<string>(type: "varchar(20)", nullable: false),
                    BaselineStatusTypeId = table.Column<short>(type: "smallint", nullable: false),
                    BaselineNumericValue = table.Column<decimal>(type: "decimal(19,6)", nullable: true),
                    BaselineTextValue = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    BaselinePeriodStart = table.Column<DateOnly>(type: "date", nullable: true),
                    BaselinePeriodEnd = table.Column<DateOnly>(type: "date", nullable: true),
                    PopulationDescription = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    TargetNumericValue = table.Column<decimal>(type: "decimal(19,6)", nullable: true),
                    TargetTextValue = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    TargetDate = table.Column<DateOnly>(type: "date", nullable: true),
                    FrequencyCode = table.Column<string>(type: "varchar(30)", nullable: false),
                    AggregationCode = table.Column<string>(type: "varchar(30)", nullable: false),
                    SourceSystemTypeId = table.Column<short>(type: "smallint", nullable: false),
                    SourceRecordKey = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    DataOwnerPersonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsGuardrail = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    InformationConfidenceTypeId = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)1),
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
                    table.PrimaryKey("PK_OutcomeMetric", x => x.OutcomeMetricId);
                    table.CheckConstraint("CK_OutcomeMetric_AggregationCode_Allowed", "[AggregationCode] IN ('AVG', 'MEDIAN', 'SUM', 'RATE', 'PERCENTILE', 'OTHER')");
                    table.CheckConstraint("CK_OutcomeMetric_BaselinePeriod_Order", "[BaselinePeriodStart] IS NULL OR [BaselinePeriodEnd] IS NULL OR [BaselinePeriodEnd] >= [BaselinePeriodStart]");
                    table.CheckConstraint("CK_OutcomeMetric_DeletedState", "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL AND [DeletedByPersonId] IS NULL) OR ([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL AND [DeletedByPersonId] IS NOT NULL)");
                    table.CheckConstraint("CK_OutcomeMetric_DirectionCode_Allowed", "[DirectionCode] IN ('INCREASE', 'DECREASE', 'MAINTAIN', 'RANGE')");
                    table.CheckConstraint("CK_OutcomeMetric_FrequencyCode_Allowed", "[FrequencyCode] IN ('DAILY', 'WEEKLY', 'MONTHLY', 'QUARTERLY', 'MILESTONE')");
                    table.CheckConstraint("CK_OutcomeMetric_OutcomeCode_NotEmpty", "LEN(TRIM([OutcomeCode])) > 0");
                    table.CheckConstraint("CK_OutcomeMetric_OutcomeName_NotEmpty", "LEN(TRIM([OutcomeName])) > 0");
                    table.ForeignKey(
                        name: "FK_OutcomeMetric_BaselineStatusType",
                        column: x => x.BaselineStatusTypeId,
                        principalSchema: "ref",
                        principalTable: "BaselineStatusType",
                        principalColumn: "TypeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OutcomeMetric_CreatedByPerson",
                        column: x => x.CreatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OutcomeMetric_DataOwnerPerson",
                        column: x => x.DataOwnerPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OutcomeMetric_DeletedByPerson",
                        column: x => x.DeletedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OutcomeMetric_InformationConfidenceType",
                        column: x => x.InformationConfidenceTypeId,
                        principalSchema: "ref",
                        principalTable: "InformationConfidenceType",
                        principalColumn: "TypeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OutcomeMetric_NarrativeVersion",
                        column: x => x.NarrativeVersionId,
                        principalSchema: "cm",
                        principalTable: "ChangeNarrativeVersion",
                        principalColumn: "ChangeNarrativeVersionId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OutcomeMetric_SourceSystemType",
                        column: x => x.SourceSystemTypeId,
                        principalSchema: "ref",
                        principalTable: "SourceSystemType",
                        principalColumn: "TypeId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OutcomeMetric_UpdatedByPerson",
                        column: x => x.UpdatedByPersonId,
                        principalSchema: "dbo",
                        principalTable: "Person",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "ref",
                table: "BaselineStatusType",
                columns: new[] { "TypeId", "Code", "CreatedAtUtc", "Description", "IsActive", "IsSystem", "Name", "SortOrder" },
                values: new object[,]
                {
                    { (short)1, "AVAILABLE", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "A reliable baseline value already exists.", true, true, "Available", (short)1 },
                    { (short)2, "NEEDS_VALIDATION", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "A baseline exists but has not been verified.", true, true, "Needs Validation", (short)2 },
                    { (short)3, "DOES_NOT_EXIST", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "No baseline value exists today.", true, true, "Does Not Exist", (short)3 },
                    { (short)4, "ESTABLISH_DURING_DISCOVERY", new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), "The baseline will be established later, during Discovery.", true, true, "Establish During Discovery", (short)4 }
                });

            migrationBuilder.CreateIndex(
                name: "UX_BaselineStatusType_Code",
                schema: "ref",
                table: "BaselineStatusType",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OutcomeMetric_BaselineStatusTypeId",
                schema: "cm",
                table: "OutcomeMetric",
                column: "BaselineStatusTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_OutcomeMetric_CreatedByPersonId",
                schema: "cm",
                table: "OutcomeMetric",
                column: "CreatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_OutcomeMetric_DataOwnerPersonId",
                schema: "cm",
                table: "OutcomeMetric",
                column: "DataOwnerPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_OutcomeMetric_DeletedByPersonId",
                schema: "cm",
                table: "OutcomeMetric",
                column: "DeletedByPersonId");

            migrationBuilder.CreateIndex(
                name: "IX_OutcomeMetric_InformationConfidenceTypeId",
                schema: "cm",
                table: "OutcomeMetric",
                column: "InformationConfidenceTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_OutcomeMetric_SourceSystemTypeId",
                schema: "cm",
                table: "OutcomeMetric",
                column: "SourceSystemTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_OutcomeMetric_TenantId",
                schema: "cm",
                table: "OutcomeMetric",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_OutcomeMetric_UpdatedByPersonId",
                schema: "cm",
                table: "OutcomeMetric",
                column: "UpdatedByPersonId");

            migrationBuilder.CreateIndex(
                name: "UX_OutcomeMetric_NarrativeVersion_OutcomeCode",
                schema: "cm",
                table: "OutcomeMetric",
                columns: new[] { "NarrativeVersionId", "OutcomeCode" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OutcomeMetric",
                schema: "cm");

            migrationBuilder.DropTable(
                name: "BaselineStatusType",
                schema: "ref");
        }
    }
}
