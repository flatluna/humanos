using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class RedesignTransformationStatusTypeAndReorganizeFolders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_TransformationStatusType_Code_NotEmpty",
                schema: "ref",
                table: "TransformationStatusType");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TransformationStatusType_SortOrder_Positive",
                schema: "ref",
                table: "TransformationStatusType");

            migrationBuilder.RenameColumn(
                name: "TypeId",
                schema: "ref",
                table: "TransformationStatusType",
                newName: "TransformationStatusTypeId");

            migrationBuilder.RenameIndex(
                name: "UX_TransformationStatusType_Code",
                schema: "ref",
                table: "TransformationStatusType",
                newName: "UQ_TransformationStatusType_Code");

            migrationBuilder.AlterColumn<string>(
                name: "Code",
                schema: "ref",
                table: "TransformationStatusType",
                type: "varchar(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(50)",
                oldMaxLength: 50);

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedByOID",
                schema: "ref",
                table: "TransformationStatusType",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsInitial",
                schema: "ref",
                table: "TransformationStatusType",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsTerminal",
                schema: "ref",
                table: "TransformationStatusType",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "RequiresReason",
                schema: "ref",
                table: "TransformationStatusType",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                schema: "ref",
                table: "TransformationStatusType",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAtUtc",
                schema: "ref",
                table: "TransformationStatusType",
                type: "datetime2(7)",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()");

            migrationBuilder.AddColumn<Guid>(
                name: "UpdatedByOID",
                schema: "ref",
                table: "TransformationStatusType",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.UpdateData(
                schema: "ref",
                table: "TransformationStatusType",
                keyColumn: "TransformationStatusTypeId",
                keyValue: (short)1,
                columns: new[] { "CreatedByOID", "IsInitial", "SortOrder", "UpdatedAtUtc", "UpdatedByOID" },
                values: new object[] { null, true, (short)10, new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), null });

            migrationBuilder.UpdateData(
                schema: "ref",
                table: "TransformationStatusType",
                keyColumn: "TransformationStatusTypeId",
                keyValue: (short)2,
                columns: new[] { "CreatedByOID", "SortOrder", "UpdatedAtUtc", "UpdatedByOID" },
                values: new object[] { null, (short)20, new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), null });

            migrationBuilder.UpdateData(
                schema: "ref",
                table: "TransformationStatusType",
                keyColumn: "TransformationStatusTypeId",
                keyValue: (short)3,
                columns: new[] { "CreatedByOID", "SortOrder", "UpdatedAtUtc", "UpdatedByOID" },
                values: new object[] { null, (short)30, new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), null });

            migrationBuilder.UpdateData(
                schema: "ref",
                table: "TransformationStatusType",
                keyColumn: "TransformationStatusTypeId",
                keyValue: (short)4,
                columns: new[] { "CreatedByOID", "SortOrder", "UpdatedAtUtc", "UpdatedByOID" },
                values: new object[] { null, (short)40, new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), null });

            migrationBuilder.UpdateData(
                schema: "ref",
                table: "TransformationStatusType",
                keyColumn: "TransformationStatusTypeId",
                keyValue: (short)5,
                columns: new[] { "CreatedByOID", "RequiresReason", "SortOrder", "UpdatedAtUtc", "UpdatedByOID" },
                values: new object[] { null, true, (short)50, new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), null });

            migrationBuilder.UpdateData(
                schema: "ref",
                table: "TransformationStatusType",
                keyColumn: "TransformationStatusTypeId",
                keyValue: (short)6,
                columns: new[] { "CreatedByOID", "IsTerminal", "SortOrder", "UpdatedAtUtc", "UpdatedByOID" },
                values: new object[] { null, true, (short)60, new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), null });

            migrationBuilder.UpdateData(
                schema: "ref",
                table: "TransformationStatusType",
                keyColumn: "TransformationStatusTypeId",
                keyValue: (short)7,
                columns: new[] { "CreatedByOID", "IsTerminal", "RequiresReason", "SortOrder", "UpdatedAtUtc", "UpdatedByOID" },
                values: new object[] { null, true, true, (short)70, new DateTime(2026, 11, 13, 0, 0, 0, 0, DateTimeKind.Utc), null });

            migrationBuilder.CreateIndex(
                name: "UQ_TransformationStatusType_SortOrder",
                schema: "ref",
                table: "TransformationStatusType",
                column: "SortOrder",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_TransformationStatusType_OneInitial",
                schema: "ref",
                table: "TransformationStatusType",
                column: "IsInitial",
                unique: true,
                filter: "[IsInitial] = 1 AND [IsActive] = 1");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TST_Code",
                schema: "ref",
                table: "TransformationStatusType",
                sql: "[Code] = UPPER([Code]) AND [Code] NOT LIKE '% %' AND LEN(TRIM([Code])) > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TST_InitialTerminal",
                schema: "ref",
                table: "TransformationStatusType",
                sql: "NOT ([IsInitial] = 1 AND [IsTerminal] = 1)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TST_SortOrder",
                schema: "ref",
                table: "TransformationStatusType",
                sql: "[SortOrder] > 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UQ_TransformationStatusType_SortOrder",
                schema: "ref",
                table: "TransformationStatusType");

            migrationBuilder.DropIndex(
                name: "UX_TransformationStatusType_OneInitial",
                schema: "ref",
                table: "TransformationStatusType");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TST_Code",
                schema: "ref",
                table: "TransformationStatusType");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TST_InitialTerminal",
                schema: "ref",
                table: "TransformationStatusType");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TST_SortOrder",
                schema: "ref",
                table: "TransformationStatusType");

            migrationBuilder.DropColumn(
                name: "CreatedByOID",
                schema: "ref",
                table: "TransformationStatusType");

            migrationBuilder.DropColumn(
                name: "IsInitial",
                schema: "ref",
                table: "TransformationStatusType");

            migrationBuilder.DropColumn(
                name: "IsTerminal",
                schema: "ref",
                table: "TransformationStatusType");

            migrationBuilder.DropColumn(
                name: "RequiresReason",
                schema: "ref",
                table: "TransformationStatusType");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                schema: "ref",
                table: "TransformationStatusType");

            migrationBuilder.DropColumn(
                name: "UpdatedAtUtc",
                schema: "ref",
                table: "TransformationStatusType");

            migrationBuilder.DropColumn(
                name: "UpdatedByOID",
                schema: "ref",
                table: "TransformationStatusType");

            migrationBuilder.RenameColumn(
                name: "TransformationStatusTypeId",
                schema: "ref",
                table: "TransformationStatusType",
                newName: "TypeId");

            migrationBuilder.RenameIndex(
                name: "UQ_TransformationStatusType_Code",
                schema: "ref",
                table: "TransformationStatusType",
                newName: "UX_TransformationStatusType_Code");

            migrationBuilder.AlterColumn<string>(
                name: "Code",
                schema: "ref",
                table: "TransformationStatusType",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(50)",
                oldMaxLength: 50);

            migrationBuilder.UpdateData(
                schema: "ref",
                table: "TransformationStatusType",
                keyColumn: "TypeId",
                keyValue: (short)1,
                column: "SortOrder",
                value: (short)1);

            migrationBuilder.UpdateData(
                schema: "ref",
                table: "TransformationStatusType",
                keyColumn: "TypeId",
                keyValue: (short)2,
                column: "SortOrder",
                value: (short)2);

            migrationBuilder.UpdateData(
                schema: "ref",
                table: "TransformationStatusType",
                keyColumn: "TypeId",
                keyValue: (short)3,
                column: "SortOrder",
                value: (short)3);

            migrationBuilder.UpdateData(
                schema: "ref",
                table: "TransformationStatusType",
                keyColumn: "TypeId",
                keyValue: (short)4,
                column: "SortOrder",
                value: (short)4);

            migrationBuilder.UpdateData(
                schema: "ref",
                table: "TransformationStatusType",
                keyColumn: "TypeId",
                keyValue: (short)5,
                column: "SortOrder",
                value: (short)5);

            migrationBuilder.UpdateData(
                schema: "ref",
                table: "TransformationStatusType",
                keyColumn: "TypeId",
                keyValue: (short)6,
                column: "SortOrder",
                value: (short)6);

            migrationBuilder.UpdateData(
                schema: "ref",
                table: "TransformationStatusType",
                keyColumn: "TypeId",
                keyValue: (short)7,
                column: "SortOrder",
                value: (short)7);

            migrationBuilder.AddCheckConstraint(
                name: "CK_TransformationStatusType_Code_NotEmpty",
                schema: "ref",
                table: "TransformationStatusType",
                sql: "LEN(TRIM([Code])) > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TransformationStatusType_SortOrder_Positive",
                schema: "ref",
                table: "TransformationStatusType",
                sql: "[SortOrder] > 0");
        }
    }
}
