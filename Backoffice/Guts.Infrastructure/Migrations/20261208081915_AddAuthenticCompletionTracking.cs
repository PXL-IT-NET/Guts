using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Guts.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAuthenticCompletionTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LastRetroactiveXpAdjustmentAmount",
                table: "StudentCourseProfiles",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastRetroactiveXpAdjustmentDate",
                table: "StudentCourseProfiles",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "NonAuthenticCompletionsCount",
                table: "StudentCourseProfiles",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "RequireAuthenticCompletion",
                table: "CourseGamificationConfigs",
                type: "bit",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LastRetroactiveXpAdjustmentAmount",
                table: "StudentCourseProfiles");

            migrationBuilder.DropColumn(
                name: "LastRetroactiveXpAdjustmentDate",
                table: "StudentCourseProfiles");

            migrationBuilder.DropColumn(
                name: "NonAuthenticCompletionsCount",
                table: "StudentCourseProfiles");

            migrationBuilder.DropColumn(
                name: "RequireAuthenticCompletion",
                table: "CourseGamificationConfigs");
        }
    }
}
