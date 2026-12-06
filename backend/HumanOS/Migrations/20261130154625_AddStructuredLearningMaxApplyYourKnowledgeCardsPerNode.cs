using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanOS.Migrations
{
    /// <inheritdoc />
    public partial class AddStructuredLearningMaxApplyYourKnowledgeCardsPerNode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MaxApplyYourKnowledgeCardsPerNode",
                schema: "dbo",
                table: "StructuredLearningDocument",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MaxApplyYourKnowledgeCardsPerNode",
                schema: "dbo",
                table: "StructuredLearningDocument");
        }
    }
}
