using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EatonvilleDanceStudio.Migrations
{
    /// <inheritdoc />
    public partial class AddCompTeamInviteAndAcceptance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "CompetitionTeamAcceptedByDirector",
                table: "Dancers",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsCompetitionTeamInvited",
                table: "Dancers",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsCompetitionTeam",
                table: "DanceClasses",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CompetitionTeamAcceptedByDirector",
                table: "Dancers");

            migrationBuilder.DropColumn(
                name: "IsCompetitionTeamInvited",
                table: "Dancers");

            migrationBuilder.DropColumn(
                name: "IsCompetitionTeam",
                table: "DanceClasses");
        }
    }
}
