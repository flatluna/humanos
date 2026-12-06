using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddChangeImpactReviewStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ReviewStatus",
                schema: "cm",
                table: "ChangeImpact",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "Accepted");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ChangeImpact_ReviewStatus",
                schema: "cm",
                table: "ChangeImpact",
                sql: "[ReviewStatus] IN ('Proposed', 'Accepted', 'Rejected')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ChangeImpact_ReviewStatus",
                schema: "cm",
                table: "ChangeImpact");

            migrationBuilder.DropColumn(
                name: "ReviewStatus",
                schema: "cm",
                table: "ChangeImpact");
        }
    }
}
