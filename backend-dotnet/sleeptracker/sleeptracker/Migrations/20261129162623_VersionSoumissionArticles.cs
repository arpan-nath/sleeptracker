using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace sleeptracker.Migrations
{
    /// <inheritdoc />
    public partial class VersionSoumissionArticles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SubmissionToken",
                table: "Articles",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SubmissionToken",
                table: "Articles");
        }
    }
}
