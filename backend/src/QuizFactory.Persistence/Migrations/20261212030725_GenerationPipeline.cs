using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuizFactory.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class GenerationPipeline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "GenerationJobId",
                table: "Quizzes",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CompletedQuizzes",
                table: "GenerationJobs",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "QueuedAt",
                table: "GenerationJobs",
                type: "timestamp with time zone",
                nullable: false,
                defaultValueSql: "CURRENT_TIMESTAMP");

            migrationBuilder.CreateIndex(
                name: "IX_Quizzes_GenerationJobId_Kind",
                table: "Quizzes",
                columns: new[] { "GenerationJobId", "Kind" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Quizzes_GenerationJobs_GenerationJobId",
                table: "Quizzes",
                column: "GenerationJobId",
                principalTable: "GenerationJobs",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Quizzes_GenerationJobs_GenerationJobId",
                table: "Quizzes");

            migrationBuilder.DropIndex(
                name: "IX_Quizzes_GenerationJobId_Kind",
                table: "Quizzes");

            migrationBuilder.DropColumn(
                name: "GenerationJobId",
                table: "Quizzes");

            migrationBuilder.DropColumn(
                name: "CompletedQuizzes",
                table: "GenerationJobs");

            migrationBuilder.DropColumn(
                name: "QueuedAt",
                table: "GenerationJobs");
        }
    }
}
