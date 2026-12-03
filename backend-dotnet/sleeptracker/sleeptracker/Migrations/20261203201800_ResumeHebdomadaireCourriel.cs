using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace sleeptracker.Migrations
{
    /// <inheritdoc />
    public partial class ResumeHebdomadaireCourriel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "LastWeeklySummaryWeek",
                table: "AspNetUsers",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WeeklySummaryEmail",
                table: "AspNetUsers",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LastWeeklySummaryWeek",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "WeeklySummaryEmail",
                table: "AspNetUsers");
        }
    }
}
