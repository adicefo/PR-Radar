using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PrRadar.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddScoringSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ScoringSettings",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    SizeWeight = table.Column<int>(type: "integer", nullable: false),
                    StalenessWeight = table.Column<int>(type: "integer", nullable: false),
                    RiskyFilesWeight = table.Column<int>(type: "integer", nullable: false),
                    ReviewStateWeight = table.Column<int>(type: "integer", nullable: false),
                    CiStatusWeight = table.Column<int>(type: "integer", nullable: false),
                    TestCoverageWeight = table.Column<int>(type: "integer", nullable: false),
                    StaleAfterDays = table.Column<int>(type: "integer", nullable: false),
                    LargeChangeLines = table.Column<int>(type: "integer", nullable: false),
                    LargeChangeFiles = table.Column<int>(type: "integer", nullable: false),
                    MediumRiskThreshold = table.Column<int>(type: "integer", nullable: false),
                    HighRiskThreshold = table.Column<int>(type: "integer", nullable: false),
                    RiskyFilePatterns = table.Column<List<string>>(type: "text[]", nullable: false),
                    TestFilePatterns = table.Column<List<string>>(type: "text[]", nullable: false),
                    SourceFilePatterns = table.Column<List<string>>(type: "text[]", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScoringSettings", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_ScoringSettings_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ScoringSettings");
        }
    }
}
