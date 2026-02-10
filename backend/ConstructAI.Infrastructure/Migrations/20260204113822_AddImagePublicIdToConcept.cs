using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ConstructAI.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddImagePublicIdToConcept : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ImagePublicId",
                table: "Concepts",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ImagePublicId",
                table: "Concepts");
        }
    }
}
