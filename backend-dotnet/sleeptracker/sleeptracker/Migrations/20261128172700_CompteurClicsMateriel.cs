using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace sleeptracker.Migrations
{
    /// <inheritdoc />
    public partial class CompteurClicsMateriel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "AffiliateClickCount",
                table: "Equipment",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AffiliateClickCount",
                table: "Equipment");
        }
    }
}
