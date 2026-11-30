using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace sleeptracker.Migrations
{
    /// <inheritdoc />
    public partial class CandidaturesRedacteurApresRefus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WriterApplications_UserId",
                table: "WriterApplications");

            migrationBuilder.CreateIndex(
                name: "IX_WriterApplications_UserId",
                table: "WriterApplications",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_WriterApplications_UserId_Pending",
                table: "WriterApplications",
                column: "UserId",
                unique: true,
                filter: "[Status] = 'Pending'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WriterApplications_UserId",
                table: "WriterApplications");

            migrationBuilder.DropIndex(
                name: "IX_WriterApplications_UserId_Pending",
                table: "WriterApplications");

            migrationBuilder.CreateIndex(
                name: "IX_WriterApplications_UserId",
                table: "WriterApplications",
                column: "UserId",
                unique: true);
        }
    }
}
