using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuizFactory.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CompletePlayerAdaptation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM "PlayerAdaptationEvents";
                UPDATE "PlayerAdaptations"
                SET "StartingDifficulty" = 2, "Version" = "Version" + 1;
                """);

            migrationBuilder.DropIndex(
                name: "IX_PlayerAdaptationEvents_AttemptId",
                table: "PlayerAdaptationEvents");

            migrationBuilder.DropIndex(
                name: "IX_PlayerAdaptationEvents_StateId_AttemptId",
                table: "PlayerAdaptationEvents");

            migrationBuilder.AddColumn<int>(
                name: "QuizKind",
                table: "PlayerAdaptationEvents",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "ScorePercent",
                table: "PlayerAdaptationEvents",
                type: "numeric",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "TopicTitle",
                table: "PlayerAdaptationEvents",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "AdaptationProcessed",
                table: "Attempts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_PlayerAdaptationEvents_AttemptId",
                table: "PlayerAdaptationEvents",
                column: "AttemptId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PlayerAdaptationEvents_AttemptId",
                table: "PlayerAdaptationEvents");

            migrationBuilder.DropColumn(
                name: "QuizKind",
                table: "PlayerAdaptationEvents");

            migrationBuilder.DropColumn(
                name: "ScorePercent",
                table: "PlayerAdaptationEvents");

            migrationBuilder.DropColumn(
                name: "TopicTitle",
                table: "PlayerAdaptationEvents");

            migrationBuilder.DropColumn(
                name: "AdaptationProcessed",
                table: "Attempts");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerAdaptationEvents_AttemptId",
                table: "PlayerAdaptationEvents",
                column: "AttemptId");

            migrationBuilder.CreateIndex(
                name: "IX_PlayerAdaptationEvents_StateId_AttemptId",
                table: "PlayerAdaptationEvents",
                columns: new[] { "StateId", "AttemptId" });
        }
    }
}
