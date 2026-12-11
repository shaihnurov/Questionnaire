using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuizFactory.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWikipediaRanking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsTrending",
                table: "Topics",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateOnly>(
                name: "RankingDay",
                table: "Topics",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceUrl",
                table: "Topics",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Summary",
                table: "Topics",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "WikipediaPageId",
                table: "Topics",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Topics_WikipediaPageId",
                table: "Topics",
                column: "WikipediaPageId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Topics_WikipediaPageId",
                table: "Topics");

            migrationBuilder.DropColumn(
                name: "IsTrending",
                table: "Topics");

            migrationBuilder.DropColumn(
                name: "RankingDay",
                table: "Topics");

            migrationBuilder.DropColumn(
                name: "SourceUrl",
                table: "Topics");

            migrationBuilder.DropColumn(
                name: "Summary",
                table: "Topics");

            migrationBuilder.DropColumn(
                name: "WikipediaPageId",
                table: "Topics");
        }
    }
}
