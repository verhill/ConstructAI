using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ConstructAI.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddLawVersionMetadata : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "IndexedAt",
                table: "KnowledgeChunks",
                type: "timestamp with time zone",
                nullable: false,
                defaultValueSql: "now()");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LawValidFrom",
                table: "KnowledgeChunks",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LawVersion",
                table: "KnowledgeChunks",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceUrl",
                table: "KnowledgeChunks",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_KnowledgeChunks_LawVersion",
                table: "KnowledgeChunks",
                column: "LawVersion");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_KnowledgeChunks_LawVersion",
                table: "KnowledgeChunks");

            migrationBuilder.DropColumn(
                name: "IndexedAt",
                table: "KnowledgeChunks");

            migrationBuilder.DropColumn(
                name: "LawValidFrom",
                table: "KnowledgeChunks");

            migrationBuilder.DropColumn(
                name: "LawVersion",
                table: "KnowledgeChunks");

            migrationBuilder.DropColumn(
                name: "SourceUrl",
                table: "KnowledgeChunks");
        }
    }
}
