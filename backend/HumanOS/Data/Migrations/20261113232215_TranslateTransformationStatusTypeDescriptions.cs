using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class TranslateTransformationStatusTypeDescriptions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                schema: "ref",
                table: "TransformationStatusType",
                keyColumn: "TypeId",
                keyValue: (short)1,
                column: "Description",
                value: "Change in preparation.");

            migrationBuilder.UpdateData(
                schema: "ref",
                table: "TransformationStatusType",
                keyColumn: "TypeId",
                keyValue: (short)2,
                column: "Description",
                value: "Waiting on the sponsor's decision.");

            migrationBuilder.UpdateData(
                schema: "ref",
                table: "TransformationStatusType",
                keyColumn: "TypeId",
                keyValue: (short)3,
                column: "Description",
                value: "Approved to start Discovery.");

            migrationBuilder.UpdateData(
                schema: "ref",
                table: "TransformationStatusType",
                keyColumn: "TypeId",
                keyValue: (short)4,
                column: "Description",
                value: "Transformation actively underway.");

            migrationBuilder.UpdateData(
                schema: "ref",
                table: "TransformationStatusType",
                keyColumn: "TypeId",
                keyValue: (short)5,
                column: "Description",
                value: "Temporarily paused.");

            migrationBuilder.UpdateData(
                schema: "ref",
                table: "TransformationStatusType",
                keyColumn: "TypeId",
                keyValue: (short)6,
                column: "Description",
                value: "Finished and closed.");

            migrationBuilder.UpdateData(
                schema: "ref",
                table: "TransformationStatusType",
                keyColumn: "TypeId",
                keyValue: (short)7,
                column: "Description",
                value: "Cancelled before completion.");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                schema: "ref",
                table: "TransformationStatusType",
                keyColumn: "TypeId",
                keyValue: (short)1,
                column: "Description",
                value: "Cambio en preparación.");

            migrationBuilder.UpdateData(
                schema: "ref",
                table: "TransformationStatusType",
                keyColumn: "TypeId",
                keyValue: (short)2,
                column: "Description",
                value: "Esperando decisión del sponsor.");

            migrationBuilder.UpdateData(
                schema: "ref",
                table: "TransformationStatusType",
                keyColumn: "TypeId",
                keyValue: (short)3,
                column: "Description",
                value: "Aprobado para Discovery.");

            migrationBuilder.UpdateData(
                schema: "ref",
                table: "TransformationStatusType",
                keyColumn: "TypeId",
                keyValue: (short)4,
                column: "Description",
                value: "Transformación activa.");

            migrationBuilder.UpdateData(
                schema: "ref",
                table: "TransformationStatusType",
                keyColumn: "TypeId",
                keyValue: (short)5,
                column: "Description",
                value: "Temporalmente detenida.");

            migrationBuilder.UpdateData(
                schema: "ref",
                table: "TransformationStatusType",
                keyColumn: "TypeId",
                keyValue: (short)6,
                column: "Description",
                value: "Terminada y cerrada.");

            migrationBuilder.UpdateData(
                schema: "ref",
                table: "TransformationStatusType",
                keyColumn: "TypeId",
                keyValue: (short)7,
                column: "Description",
                value: "Cancelada antes de concluir.");
        }
    }
}
