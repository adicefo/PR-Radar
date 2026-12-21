using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PrRadar.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddReviewSignals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ReviewerOnly",
                table: "TrackedRepositoryUsers",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "UnresolvedCommentsWeight",
                table: "ScoringSettings",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "UnresolvedThreads",
                table: "PullRequests",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FailureReason",
                table: "PullRequestChecks",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ReviewerOnly",
                table: "TrackedRepositoryUsers");

            migrationBuilder.DropColumn(
                name: "UnresolvedCommentsWeight",
                table: "ScoringSettings");

            migrationBuilder.DropColumn(
                name: "UnresolvedThreads",
                table: "PullRequests");

            migrationBuilder.DropColumn(
                name: "FailureReason",
                table: "PullRequestChecks");
        }
    }
}
