using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ConstructAI.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class UpgradeToVoyageEmbeddings : Migration
    {
        /// <summary>
        /// Trunkerar knowledge base — embeddings från SimpleHash är inte
        /// kompatibla med Voyage. Re-indexera efter applicering.
        /// Voyage voyage-3-large genererar 1024-dimensionella vektorer,
        /// SimpleHash genererade 128-dimensionella hashvektorer.
        /// </summary>
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("TRUNCATE TABLE \"KnowledgeChunks\";");
        }

        /// <summary>
        /// Down är tom — trunkering av data kan inte reverseras automatiskt.
        /// </summary>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Trunkering kan inte ångras. Re-indexera med SimpleHash om nödvändigt.
        }
    }
}
