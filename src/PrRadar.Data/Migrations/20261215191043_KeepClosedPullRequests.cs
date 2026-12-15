using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PrRadar.Data.Migrations
{
    /// <inheritdoc />
    public partial class KeepClosedPullRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "DetailsSyncedAt",
                table: "PullRequests",
                type: "timestamp with time zone",
                nullable: true,
                oldClrType: typeof(DateTimeOffset),
                oldType: "timestamp with time zone");

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "ChecksSyncedAt",
                table: "PullRequests",
                type: "timestamp with time zone",
                nullable: true,
                oldClrType: typeof(DateTimeOffset),
                oldType: "timestamp with time zone");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ClosedAt",
                table: "PullRequests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "MergedAt",
                table: "PullRequests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "State",
                table: "PullRequests",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Open"); // every row stored before this migration is an open pull request

            migrationBuilder.CreateIndex(
                name: "IX_PullRequests_TrackedRepositoryId_State",
                table: "PullRequests",
                columns: new[] { "TrackedRepositoryId", "State" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The old schema has no closed pull requests and no "never fetched" times: drop rows it cannot hold
            // (the next sync fetches any open ones again).
            migrationBuilder.Sql(
                "DELETE FROM \"PullRequests\" WHERE \"State\" <> 'Open' OR \"DetailsSyncedAt\" IS NULL OR \"ChecksSyncedAt\" IS NULL;");

            migrationBuilder.DropIndex(
                name: "IX_PullRequests_TrackedRepositoryId_State",
                table: "PullRequests");

            migrationBuilder.DropColumn(
                name: "ClosedAt",
                table: "PullRequests");

            migrationBuilder.DropColumn(
                name: "MergedAt",
                table: "PullRequests");

            migrationBuilder.DropColumn(
                name: "State",
                table: "PullRequests");

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "DetailsSyncedAt",
                table: "PullRequests",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                oldClrType: typeof(DateTimeOffset),
                oldType: "timestamp with time zone",
                oldNullable: true);

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "ChecksSyncedAt",
                table: "PullRequests",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)),
                oldClrType: typeof(DateTimeOffset),
                oldType: "timestamp with time zone",
                oldNullable: true);
        }
    }
}
