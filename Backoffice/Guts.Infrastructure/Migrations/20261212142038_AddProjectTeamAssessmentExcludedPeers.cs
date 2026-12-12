using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Guts.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddProjectTeamAssessmentExcludedPeers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ProjectTeamAssessmentExcludedPeers",
                columns: table => new
                {
                    ProjectTeamAssessmentId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectTeamAssessmentExcludedPeers", x => new { x.ProjectTeamAssessmentId, x.UserId });
                    table.ForeignKey(
                        name: "FK_ProjectTeamAssessmentExcludedPeers_ProjectTeamAssessments_ProjectTeamAssessmentId",
                        column: x => x.ProjectTeamAssessmentId,
                        principalTable: "ProjectTeamAssessments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ProjectTeamAssessmentExcludedPeers_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProjectTeamAssessmentExcludedPeers_UserId",
                table: "ProjectTeamAssessmentExcludedPeers",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProjectTeamAssessmentExcludedPeers");
        }
    }
}
