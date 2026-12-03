using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace sleeptracker.Migrations
{
    /// <inheritdoc />
    public partial class FuseauHoraireDesSaisies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RecordedTimeZoneId",
                table: "SleepEntries",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "UTC");

            migrationBuilder.AddColumn<string>(
                name: "RecordedTimeZoneId",
                table: "HabitEntries",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "UTC");

            // Les anciennes heures sont locales : reprendre le fuseau du profil avant tout changement ultérieur.
            // EXEC diffère la compilation de la requête dans le script de migration idempotent.
            migrationBuilder.Sql("""
                EXEC(N'UPDATE entry
                    SET [RecordedTimeZoneId] = COALESCE(NULLIF(LTRIM(RTRIM([user].[Timezone])), N''''), N''UTC'')
                    FROM [SleepEntries] AS entry JOIN [AspNetUsers] AS [user] ON [user].[Id] = entry.[UserId]');
                EXEC(N'UPDATE entry
                    SET [RecordedTimeZoneId] = COALESCE(NULLIF(LTRIM(RTRIM([user].[Timezone])), N''''), N''UTC'')
                    FROM [HabitEntries] AS entry JOIN [AspNetUsers] AS [user] ON [user].[Id] = entry.[UserId]');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RecordedTimeZoneId",
                table: "SleepEntries");

            migrationBuilder.DropColumn(
                name: "RecordedTimeZoneId",
                table: "HabitEntries");
        }
    }
}
